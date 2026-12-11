using FeeLedger.Domain.Branches;
using FeeLedger.Domain.Common;
using FeeLedger.Domain.Students;

namespace FeeLedger.Domain.Ledger;

/// <summary>
/// Undoes one payment (FR-RV-01..04, BR-11). It is a new row linked one-to-one to the payment; the
/// payment itself is never changed, and its receipt number is never issued again (FR-RC-04).
/// </summary>
public sealed class Reversal : Entity
{
    public const int ReasonMinLength = 5;
    public const int ReasonMaxLength = 500;

    private Reversal() { } // EF Core

    public Guid PaymentId { get; private set; }

    public Guid StudentId { get; private set; }

    /// <summary>The branch that took the original payment: the collection report counts the reversal there.</summary>
    public Guid PaymentBranchId { get; private set; }

    /// <summary>The branch in the top dropdown when the reversal was made, kept for audit.</summary>
    public Guid ReversingBranchId { get; private set; }

    public long Amount { get; private set; }

    public string Reason { get; private set; } = null!;

    public DateTimeOffset ReversedAt { get; private set; }

    /// <summary>The student's due right after this reversal.</summary>
    public long DueAfter { get; private set; }

    /// <summary>Who reversed it (EX-02), from the reversing branch's cashier list.</summary>
    public Guid? CashierId { get; private set; }

    /// <summary>The cashier's name as it was at the time.</summary>
    public string? CashierName { get; private set; }

    public string IdempotencyKey { get; private set; } = null!;

    public string RequestFingerprint { get; private set; } = null!;

    /// <summary>Trims the reason; it must then be 5–500 characters.</summary>
    public static string NormalizeReason(string? reason) => reason?.Trim() ?? string.Empty;

    /// <summary>
    /// Reverses <paramref name="payment"/> and takes its amount back off the student's paid total,
    /// so the due rises by that amount. The caller holds the student's row lock and has checked that
    /// the payment is not already reversed (the unique index on <c>payment_id</c> is the backstop).
    /// </summary>
    public static Reversal Record(
        Payment payment,
        Student student,
        Guid reversingBranchId,
        string reason,
        DateTimeOffset now,
        string idempotencyKey,
        string requestFingerprint,
        Cashier? cashier = null)
    {
        ArgumentNullException.ThrowIfNull(payment);
        ArgumentNullException.ThrowIfNull(student);
        if (cashier is not null && cashier.BranchId != reversingBranchId)
        {
            throw new DomainException("The cashier works at another branch.");
        }

        if (payment.StudentId != student.Id)
        {
            throw new DomainException("The payment belongs to another student.");
        }

        var normalized = NormalizeReason(reason);
        if (normalized.Length is < ReasonMinLength or > ReasonMaxLength)
        {
            throw new DomainException($"Reason must be {ReasonMinLength}–{ReasonMaxLength} characters.");
        }

        if (string.IsNullOrEmpty(idempotencyKey) || idempotencyKey.Length > Payment.IdempotencyKeyMaxLength)
        {
            throw new DomainException($"Idempotency key must be 1–{Payment.IdempotencyKeyMaxLength} characters.");
        }

        if (requestFingerprint is not { Length: Payment.FingerprintLength })
        {
            throw new DomainException("Request fingerprint must be a SHA-256 hex string.");
        }

        student.ApplyReversal(payment.Amount);

        var utc = now.ToUniversalTime();
        return new Reversal
        {
            PaymentId = payment.Id,
            StudentId = student.Id,
            PaymentBranchId = payment.BranchId,
            ReversingBranchId = reversingBranchId,
            Amount = payment.Amount,
            Reason = normalized,
            ReversedAt = utc.AddTicks(-(utc.Ticks % 10)), // timestamptz precision, see Payment
            DueAfter = student.Due,
            CashierId = cashier?.Id,
            CashierName = cashier?.Name,
            IdempotencyKey = idempotencyKey,
            RequestFingerprint = requestFingerprint,
        };
    }
}
