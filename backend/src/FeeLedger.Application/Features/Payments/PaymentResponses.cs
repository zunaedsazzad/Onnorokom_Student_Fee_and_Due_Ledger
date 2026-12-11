using FeeLedger.Application.Common.Errors;
using FeeLedger.Domain.Ledger;

namespace FeeLedger.Application.Features.Payments;

/// <summary>A saved payment.</summary>
public sealed record PaymentResponse(
    Guid Id,
    Guid StudentId,
    Guid BranchId,
    string BranchName,
    string ReceiptNo,
    long Amount,
    DateTimeOffset ReceivedAt,
    DateTimeOffset RecordedAt,
    long DueAfter,
    string Method,
    string? TransactionId,
    string? CashierName)
{
    public static PaymentResponse From(Payment payment, string branchName)
    {
        ArgumentNullException.ThrowIfNull(payment);
        return new(payment.Id, payment.StudentId, payment.BranchId, branchName, payment.ReceiptNo, payment.Amount,
            payment.ReceivedAt, payment.RecordedAt, payment.DueAfter, payment.Method, payment.TransactionId,
            payment.CashierName);
    }
}

/// <summary>
/// <c>POST /students/{id}/payments</c> result (FR-PY-07): the payment, its receipt number and the
/// due right after it. A replay returns exactly this body again, so <see cref="Due"/> is the due
/// after the original payment, not today's due.
/// </summary>
public sealed record RecordPaymentResponse(PaymentResponse Payment, string ReceiptNo, long Due)
{
    public static RecordPaymentResponse From(Payment payment, string branchName)
    {
        ArgumentNullException.ThrowIfNull(payment);
        return new(PaymentResponse.From(payment, branchName), payment.ReceiptNo, payment.DueAfter);
    }
}

/// <summary>The handler's answer: the body, and whether it replays an earlier request (200) or is new (201).</summary>
public sealed record RecordPaymentOutcome(RecordPaymentResponse Response, bool Replayed);

/// <summary>What Redis keeps per idempotency key for 24 h: the request fingerprint and the response.</summary>
public sealed record StoredPaymentResponse(string Fingerprint, RecordPaymentResponse Response);

/// <summary>
/// <c>GET /payments/{id}</c>: everything a printed receipt shows (FR-RC-05). Times are written in
/// Dhaka time by the API's JSON settings.
/// </summary>
public sealed record ReceiptResponse(
    Guid PaymentId,
    string ReceiptNo,
    long Amount,
    DateTimeOffset ReceivedAt,
    DateTimeOffset RecordedAt,
    long DueAfter,
    string Status,
    Guid StudentId,
    string StudentName,
    string RegistrationNo,
    string ProgramName,
    Guid BranchId,
    string BranchName,
    string BranchCode,
    string Method,
    string? TransactionId,
    string? CashierName);

public static class PaymentErrors
{
    public static NotFoundException NotFound(Guid id) =>
        new($"Payment {id} was not found.", ErrorCodes.PaymentNotFound);

    /// <summary>FR-RV-02: a payment can be reversed only once.</summary>
    public static ConflictException AlreadyReversed(string receiptNo) =>
        new($"Receipt {receiptNo} was already reversed. A payment can be reversed only once.",
            ErrorCodes.PaymentAlreadyReversed);

    /// <summary>"Amount 8000 is more than the current due of 7300." (FR-PY-03).</summary>
    public static BusinessRuleException AmountExceedsDue(long amount, long due) =>
        new($"Amount {amount} is more than the current due of {due}.", ErrorCodes.AmountExceedsDue,
            new Dictionary<string, string[]>(StringComparer.Ordinal)
            {
                ["amount"] = [$"Amount {amount} is more than the current due of {due}."],
            });

    public static BadRequestException ReceivedInFuture(DateTimeOffset now) =>
        new($"Received time cannot be later than now ({DhakaText(now)} Dhaka time).", ErrorCodes.ReceivedAtInFuture,
            Field("receivedAt", "Received time cannot be in the future."));

    public static ConflictException TransactionIdUsed(string method, string transactionId) =>
        ConflictException.ForField("transactionId",
            $"{method} transaction {transactionId} is already on another receipt.", ErrorCodes.TransactionIdUsed);

    public static BusinessRuleException ReceivedTooLongAgo(DateOnly earliest) =>
        new($"Received time can be at most one day back: on or after {earliest.ToString("dd MMM yyyy", System.Globalization.CultureInfo.InvariantCulture)} 00:00 Dhaka time. " +
            "Older payments would change a day that is already reported.", ErrorCodes.ReceivedAtTooOld,
            Field("receivedAt", "Received time can only be today or yesterday."));

    private static string DhakaText(DateTimeOffset instant) =>
        Domain.Time.DhakaTime.ToDhaka(instant).ToString("dd MMM yyyy, HH:mm", System.Globalization.CultureInfo.InvariantCulture);

    private static Dictionary<string, string[]> Field(string name, string message) =>
        new(StringComparer.Ordinal) { [name] = [message] };
}
