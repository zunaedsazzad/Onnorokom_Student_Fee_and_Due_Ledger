using FeeLedger.Application.Common;
using FeeLedger.Application.Common.Abstractions;
using FeeLedger.Application.Common.Errors;
using FeeLedger.Application.Common.Idempotency;
using FeeLedger.Application.Common.Validation;
using FeeLedger.Application.Features.Branches;
using FeeLedger.Application.Features.Students;
using FeeLedger.Domain.Ledger;
using FeeLedger.Domain.Time;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace FeeLedger.Application.Features.Payments;

/// <summary>
/// <c>POST /students/{id}/payments</c> body. <see cref="Amount"/> is a <c>decimal</c> so 1500.50
/// gets a field error instead of a silent rounding; <see cref="ReceivedAt"/> must carry an offset
/// and defaults to the server time; <see cref="BranchId"/> is the branch in the top dropdown.
/// </summary>
public sealed record RecordPaymentRequest(decimal? Amount, DateTimeOffset? ReceivedAt, Guid? BranchId);

public sealed class RecordPaymentRequestValidator : AbstractValidator<RecordPaymentRequest>
{
    public RecordPaymentRequestValidator()
    {
        RuleFor(x => x.Amount).NotNull().WithMessage("Amount is required.");
        RuleFor(x => x.Amount!.Value)
            .GreaterThan(0).WithMessage("Amount must be more than 0.")
            .LessThanOrEqualTo(Payment.MaxAmount).WithMessage("Amount is too large.")
            .WholeTaka()
            .When(x => x.Amount is not null)
            .OverridePropertyName("Amount");

        RuleFor(x => x.BranchId)
            .Must(id => id is not null && id != Guid.Empty).WithMessage("Choose a branch first.");
    }
}

/// <summary>
/// Takes a payment (FR-PY-01..08, BR-07/08/10/12/14).
/// <list type="number">
/// <item>Redis fast path: a key seen in the last 24 h replays (same request) or is refused (different request).</item>
/// <item>One READ COMMITTED transaction: lock the student row; look the key up again in <c>payments</c>
/// (now reliable, because any earlier payment with it for this student has committed); check the time
/// rules, the branch and the due; take the branch's next receipt serial; insert and commit.</item>
/// <item>After commit, cache the response for 24 h.</item>
/// <item>Backstop: if the same key raced on two students, the unique index rejects the second insert,
/// which then replays or is refused like any other reuse.</item>
/// </list>
/// A replay never re-checks the time rules: it returns what happened, even days later.
/// </summary>
public sealed class RecordPaymentHandler(
    IAppDbContext db,
    ITransactionRunner transactions,
    ILedgerLocks locks,
    ICacheService cache,
    TimeProvider clock) : IHandler
{
    public static readonly TimeSpan ReplayCacheTtl = TimeSpan.FromHours(24);

    private const string CacheScope = "payment";

    public async Task<RecordPaymentOutcome> HandleAsync(Guid studentId, string idempotencyKey,
        RecordPaymentRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!IdempotencyKey.IsValid(idempotencyKey))
        {
            throw IdempotencyKey.Required();
        }

        var amount = (long)request.Amount!.Value;
        var branchId = request.BranchId!.Value;
        var fingerprint = IdempotencyKey.Fingerprint(studentId, amount, request.ReceivedAt, branchId);
        var cacheKey = CacheKeys.Idempotency(CacheScope, idempotencyKey);

        var cached = await cache.GetAsync<StoredPaymentResponse>(cacheKey, ct).ConfigureAwait(false);
        if (cached is not null)
        {
            return ReplayOrRefuse(cached.Fingerprint, cached.Response, fingerprint);
        }

        RecordPaymentOutcome outcome;
        try
        {
            outcome = await transactions.ExecuteAsync(
                innerCt => RecordAsync(studentId, idempotencyKey, fingerprint, amount, request.ReceivedAt, branchId, innerCt),
                ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not AppException && !ct.IsCancellationRequested)
        {
            // Most likely the unique index on idempotency_key: the same key won a race on another student.
            var stored = await FindByKeyAsync(idempotencyKey, ct).ConfigureAwait(false);
            if (stored is null)
            {
                throw;
            }

            outcome = ReplayOrRefuse(stored.Fingerprint, stored.Response, fingerprint);
        }

        await cache.SetAsync(cacheKey, new StoredPaymentResponse(fingerprint, outcome.Response), ReplayCacheTtl, ct)
            .ConfigureAwait(false);
        return outcome;
    }

    private async Task<RecordPaymentOutcome> RecordAsync(Guid studentId, string idempotencyKey, string fingerprint,
        long amount, DateTimeOffset? receivedAt, Guid branchId, CancellationToken ct)
    {
        if (!await locks.LockStudentAsync(studentId, ct).ConfigureAwait(false))
        {
            throw StudentErrors.NotFound(studentId);
        }

        var stored = await FindByKeyAsync(idempotencyKey, ct).ConfigureAwait(false);
        if (stored is not null)
        {
            return ReplayOrRefuse(stored.Fingerprint, stored.Response, fingerprint);
        }

        var now = clock.GetUtcNow();
        EnsureReceivedAtAllowed(receivedAt, now);

        var branch = await db.Branches.AsNoTracking()
            .Where(b => b.Id == branchId)
            .Select(b => new { b.Name, b.Code })
            .FirstOrDefaultAsync(ct).ConfigureAwait(false)
            ?? throw BranchErrors.NotFound(branchId);

        // Read after the lock: this is the latest committed balance, and nobody can change it until we commit.
        var student = await db.Students.FirstAsync(s => s.Id == studentId, ct).ConfigureAwait(false);
        if (amount > student.Due)
        {
            throw PaymentErrors.AmountExceedsDue(amount, student.Due);
        }

        var serial = await locks.NextReceiptSerialAsync(branchId, ct).ConfigureAwait(false)
            ?? throw BranchErrors.NotFound(branchId);

        var payment = Payment.Record(student, branchId, branch.Code, serial, amount, receivedAt, now,
            idempotencyKey, fingerprint);
        db.Payments.Add(payment);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);

        return new RecordPaymentOutcome(RecordPaymentResponse.From(payment, branch.Name), Replayed: false);
    }

    /// <summary>BR-10: not in the future. BR-14: the Dhaka date is today or yesterday.</summary>
    private static void EnsureReceivedAtAllowed(DateTimeOffset? receivedAt, DateTimeOffset now)
    {
        if (receivedAt is null)
        {
            return;
        }

        if (receivedAt.Value > now)
        {
            throw PaymentErrors.ReceivedInFuture(now);
        }

        var earliest = DhakaTime.DateOf(now).AddDays(-1);
        if (DhakaTime.DateOf(receivedAt.Value) < earliest)
        {
            throw PaymentErrors.ReceivedTooLongAgo(earliest);
        }
    }

    private static RecordPaymentOutcome ReplayOrRefuse(string storedFingerprint, RecordPaymentResponse response,
        string fingerprint) =>
        string.Equals(storedFingerprint, fingerprint, StringComparison.Ordinal)
            ? new RecordPaymentOutcome(response, Replayed: true)
            : throw IdempotencyKey.Reused();

    private async Task<StoredPaymentResponse?> FindByKeyAsync(string idempotencyKey, CancellationToken ct)
    {
        var row = await (
                from p in db.Payments.AsNoTracking()
                join b in db.Branches on p.BranchId equals b.Id
                where p.IdempotencyKey == idempotencyKey
                select new { Payment = p, BranchName = b.Name })
            .FirstOrDefaultAsync(ct).ConfigureAwait(false);
        return row is null
            ? null
            : new StoredPaymentResponse(row.Payment.RequestFingerprint,
                RecordPaymentResponse.From(row.Payment, row.BranchName));
    }
}
