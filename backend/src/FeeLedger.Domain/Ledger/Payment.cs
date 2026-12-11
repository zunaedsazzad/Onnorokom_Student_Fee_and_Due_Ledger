using FeeLedger.Domain.Branches;
using FeeLedger.Domain.Common;
using FeeLedger.Domain.Programs;
using FeeLedger.Domain.Students;

namespace FeeLedger.Domain.Ledger;

/// <summary>
/// Money taken from a student at a branch (FR-PY-01). Append-only: there is no way to edit or
/// delete a payment; a mistake is undone by a reversal (FR-PY-06, BR-11).
/// </summary>
public sealed class Payment : Entity
{
    /// <summary>No student can owe more than 50 courses at the highest fee.</summary>
    public const long MaxAmount = AcademicProgram.MaxCourses * Course.MaxFee;

    /// <summary>Longest accepted <c>Idempotency-Key</c> header value.</summary>
    public const int IdempotencyKeyMaxLength = 64;

    /// <summary>SHA-256 of the request, as 64 lowercase hex characters.</summary>
    public const int FingerprintLength = 64;

    private Payment() { } // EF Core

    public Guid StudentId { get; private set; }

    /// <summary>The branch that took the money; its code starts the receipt number (FR-PY-05).</summary>
    public Guid BranchId { get; private set; }

    /// <summary>The branch's receipt serial, 1, 2, 3, … with no gaps (FR-RC-02).</summary>
    public long Serial { get; private set; }

    public string ReceiptNo { get; private set; } = null!;

    public long Amount { get; private set; }

    /// <summary>When the cashier got the money; defaults to <see cref="RecordedAt"/> (FR-PY-04).</summary>
    public DateTimeOffset ReceivedAt { get; private set; }

    /// <summary>When the server saved the payment.</summary>
    public DateTimeOffset RecordedAt { get; private set; }

    /// <summary>The student's due right after this payment, so a replay or a receipt can show it.</summary>
    public long DueAfter { get; private set; }

    /// <summary>One of <see cref="PaymentMethod.All"/>; <c>Cash</c> for every payment before EX-03.</summary>
    public string Method { get; private set; } = PaymentMethod.Cash;

    /// <summary>The bKash/Nagad/card/bank reference; null for cash.</summary>
    public string? TransactionId { get; private set; }

    /// <summary>Who took the money (EX-02), when the branch has a cashier list.</summary>
    public Guid? CashierId { get; private set; }

    /// <summary>The cashier's name as it was at the time, printed on the receipt.</summary>
    public string? CashierName { get; private set; }

    public string IdempotencyKey { get; private set; } = null!;

    /// <summary>Identifies the request a key was first used with; a different request with the same key is refused.</summary>
    public string RequestFingerprint { get; private set; } = null!;

    /// <summary>
    /// Records a payment and moves it onto the student's balance. The caller holds the student's row
    /// lock and has taken <paramref name="serial"/> from the branch counter in the same transaction.
    /// </summary>
    public static Payment Record(
        Student student,
        Guid branchId,
        short branchCode,
        long serial,
        long amount,
        DateTimeOffset? receivedAt,
        DateTimeOffset now,
        string idempotencyKey,
        string requestFingerprint,
        string method = PaymentMethod.Cash,
        string? transactionId = null,
        Cashier? cashier = null)
    {
        ArgumentNullException.ThrowIfNull(student);
        PaymentMethod.EnsureValid(method, transactionId);
        if (cashier is not null && cashier.BranchId != branchId)
        {
            throw new DomainException("The cashier works at another branch.");
        }

        if (string.IsNullOrEmpty(idempotencyKey) || idempotencyKey.Length > IdempotencyKeyMaxLength)
        {
            throw new DomainException($"Idempotency key must be 1–{IdempotencyKeyMaxLength} characters.");
        }

        if (requestFingerprint is not { Length: FingerprintLength })
        {
            throw new DomainException("Request fingerprint must be a SHA-256 hex string.");
        }

        var recordedAt = Microseconds(now);
        var received = receivedAt is null ? recordedAt : Microseconds(receivedAt.Value);
        if (received > recordedAt)
        {
            throw new DomainException("A payment cannot be received in the future.");
        }

        student.ApplyPayment(amount);

        return new Payment
        {
            StudentId = student.Id,
            BranchId = branchId,
            Serial = serial,
            ReceiptNo = ReceiptNumber.Format(branchCode, serial),
            Amount = amount,
            ReceivedAt = received,
            RecordedAt = recordedAt,
            DueAfter = student.Due,
            Method = method,
            TransactionId = transactionId,
            CashierId = cashier?.Id,
            CashierName = cashier?.Name,
            IdempotencyKey = idempotencyKey,
            RequestFingerprint = requestFingerprint,
        };
    }

    /// <summary>
    /// UTC with microsecond precision, exactly what <c>timestamptz</c> stores, so the first response
    /// and every later replay read from the database show the same instant.
    /// </summary>
    private static DateTimeOffset Microseconds(DateTimeOffset value)
    {
        var utc = value.ToUniversalTime();
        return utc.AddTicks(-(utc.Ticks % 10));
    }
}
