using FeeLedger.Application.Common;
using FeeLedger.Application.Common.Abstractions;
using FeeLedger.Application.Common.Errors;
using FeeLedger.Application.Common.Idempotency;
using FeeLedger.Application.Features.Branches;
using FeeLedger.Domain.Ledger;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace FeeLedger.Application.Features.Payments;

/// <summary><c>POST /payments/{id}/reversal</c> body. <see cref="BranchId"/> is the branch in the top dropdown.</summary>
public sealed record ReversePaymentRequest(string? Reason, Guid? BranchId, Guid? CashierId = null);

public sealed class ReversePaymentRequestValidator : AbstractValidator<ReversePaymentRequest>
{
    public ReversePaymentRequestValidator()
    {
        RuleFor(x => x.Reason)
            .Must(r => Reversal.NormalizeReason(r).Length >= Reversal.ReasonMinLength)
            .WithMessage($"Give a reason of at least {Reversal.ReasonMinLength} characters.")
            .Must(r => Reversal.NormalizeReason(r).Length <= Reversal.ReasonMaxLength)
            .WithMessage($"Reason can be at most {Reversal.ReasonMaxLength} characters.");

        RuleFor(x => x.BranchId)
            .Must(id => id is not null && id != Guid.Empty).WithMessage("Choose a branch first.");

        RuleFor(x => x.CashierId)
            .Must(id => id != Guid.Empty).WithMessage("Choose a cashier.")
            .When(x => x.CashierId is not null);
    }
}

/// <summary>A saved reversal.</summary>
public sealed record ReversalResponse(
    Guid Id,
    Guid PaymentId,
    Guid StudentId,
    string ReceiptNo,
    long Amount,
    string Reason,
    DateTimeOffset ReversedAt,
    Guid PaymentBranchId,
    Guid ReversingBranchId,
    string ReversingBranchName,
    long DueAfter,
    string? CashierName);

/// <summary><c>POST /payments/{id}/reversal</c> result: the reversal and the due right after it.</summary>
public sealed record ReversePaymentResponse(ReversalResponse Reversal, long Due)
{
    public static ReversePaymentResponse From(Reversal reversal, string receiptNo, string reversingBranchName)
    {
        ArgumentNullException.ThrowIfNull(reversal);
        return new(new ReversalResponse(reversal.Id, reversal.PaymentId, reversal.StudentId, receiptNo, reversal.Amount,
            reversal.Reason, reversal.ReversedAt, reversal.PaymentBranchId, reversal.ReversingBranchId,
            reversingBranchName, reversal.DueAfter, reversal.CashierName), reversal.DueAfter);
    }
}

public sealed record ReversePaymentOutcome(ReversePaymentResponse Response, bool Replayed);

public sealed record StoredReversalResponse(string Fingerprint, ReversePaymentResponse Response);

/// <summary>
/// Reverses a payment once (FR-RV-01..04, BR-11), with the same idempotency rules as payments (D-42).
/// In one transaction: find the payment (404), lock its student, then look the key up <b>before</b>
/// the "already reversed" check, so a retry of a successful reversal replays with 200 instead of
/// getting 409. Reversals take no receipt number, so only the student row is locked.
/// </summary>
public sealed class ReversePaymentHandler(
    IAppDbContext db,
    ITransactionRunner transactions,
    ILedgerLocks locks,
    ICacheService cache,
    TimeProvider clock) : IHandler
{
    private const string CacheScope = "reversal";

    public async Task<ReversePaymentOutcome> HandleAsync(Guid paymentId, string idempotencyKey,
        ReversePaymentRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!IdempotencyKey.IsValid(idempotencyKey))
        {
            throw IdempotencyKey.Required();
        }

        var reason = Reversal.NormalizeReason(request.Reason);
        var branchId = request.BranchId!.Value;
        // Without a cashier the hash is exactly the one from before EX-02.
        var fingerprint = request.CashierId is { } cashierId
            ? IdempotencyKey.Fingerprint(paymentId, reason, branchId, cashierId)
            : IdempotencyKey.Fingerprint(paymentId, reason, branchId);
        var cacheKey = CacheKeys.Idempotency(CacheScope, idempotencyKey);

        var cached = await cache.GetAsync<StoredReversalResponse>(cacheKey, ct).ConfigureAwait(false);
        if (cached is not null)
        {
            return ReplayOrRefuse(cached.Fingerprint, cached.Response, fingerprint);
        }

        ReversePaymentOutcome outcome;
        try
        {
            outcome = await transactions.ExecuteAsync(
                innerCt => ReverseAsync(paymentId, idempotencyKey, fingerprint, reason, branchId, request.CashierId, innerCt),
                ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not AppException && !ct.IsCancellationRequested)
        {
            // The same key won a race on another payment. A second reversal of this payment cannot get
            // here (it queues on the student lock); if it did, the translator turns it into 409.
            var stored = await FindByKeyAsync(idempotencyKey, ct).ConfigureAwait(false);
            if (stored is null)
            {
                throw;
            }

            outcome = ReplayOrRefuse(stored.Fingerprint, stored.Response, fingerprint);
        }

        await cache.SetAsync(cacheKey, new StoredReversalResponse(fingerprint, outcome.Response),
            RecordPaymentHandler.ReplayCacheTtl, ct).ConfigureAwait(false);
        return outcome;
    }

    private async Task<ReversePaymentOutcome> ReverseAsync(Guid paymentId, string idempotencyKey, string fingerprint,
        string reason, Guid branchId, Guid? cashierId, CancellationToken ct)
    {
        var studentId = await db.Payments.AsNoTracking()
            .Where(p => p.Id == paymentId)
            .Select(p => (Guid?)p.StudentId)
            .FirstOrDefaultAsync(ct).ConfigureAwait(false)
            ?? throw PaymentErrors.NotFound(paymentId);

        await locks.LockStudentAsync(studentId, ct).ConfigureAwait(false);

        var stored = await FindByKeyAsync(idempotencyKey, ct).ConfigureAwait(false);
        if (stored is not null)
        {
            return ReplayOrRefuse(stored.Fingerprint, stored.Response, fingerprint);
        }

        var payment = await db.Payments.AsNoTracking().FirstAsync(p => p.Id == paymentId, ct).ConfigureAwait(false);
        var existing = await db.Reversals.AsNoTracking()
            .Where(r => r.PaymentId == paymentId)
            .Select(r => new { r.ReversedAt })
            .FirstOrDefaultAsync(ct).ConfigureAwait(false);
        if (existing is not null)
        {
            throw PaymentErrors.AlreadyReversed(payment.ReceiptNo);
        }

        var branchName = await db.Branches.AsNoTracking()
            .Where(b => b.Id == branchId)
            .Select(b => b.Name)
            .FirstOrDefaultAsync(ct).ConfigureAwait(false)
            ?? throw BranchErrors.NotFound(branchId);

        var cashier = await CashierErrors.ForBranchAsync(db, cashierId, branchId, ct).ConfigureAwait(false);
        var student = await db.Students.FirstAsync(s => s.Id == studentId, ct).ConfigureAwait(false);
        var reversal = Reversal.Record(payment, student, branchId, reason, clock.GetUtcNow(), idempotencyKey, fingerprint,
            cashier);
        db.Reversals.Add(reversal);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);

        return new ReversePaymentOutcome(ReversePaymentResponse.From(reversal, payment.ReceiptNo, branchName), Replayed: false);
    }

    private static ReversePaymentOutcome ReplayOrRefuse(string storedFingerprint, ReversePaymentResponse response,
        string fingerprint) =>
        string.Equals(storedFingerprint, fingerprint, StringComparison.Ordinal)
            ? new ReversePaymentOutcome(response, Replayed: true)
            : throw IdempotencyKey.Reused();

    private async Task<StoredReversalResponse?> FindByKeyAsync(string idempotencyKey, CancellationToken ct)
    {
        var row = await (
                from r in db.Reversals.AsNoTracking()
                join p in db.Payments on r.PaymentId equals p.Id
                join b in db.Branches on r.ReversingBranchId equals b.Id
                where r.IdempotencyKey == idempotencyKey
                select new { Reversal = r, p.ReceiptNo, BranchName = b.Name })
            .FirstOrDefaultAsync(ct).ConfigureAwait(false);
        return row is null
            ? null
            : new StoredReversalResponse(row.Reversal.RequestFingerprint,
                ReversePaymentResponse.From(row.Reversal, row.ReceiptNo, row.BranchName));
    }
}
