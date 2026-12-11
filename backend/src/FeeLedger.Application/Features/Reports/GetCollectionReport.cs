using FeeLedger.Application.Common;
using FeeLedger.Application.Common.Abstractions;
using FeeLedger.Application.Features.Branches;
using FeeLedger.Domain.Branches;
using FeeLedger.Domain.Ledger;
using FeeLedger.Domain.Time;
using Microsoft.EntityFrameworkCore;

namespace FeeLedger.Application.Features.Reports;

/// <summary>A payment taken at the branch on the report's day. Deliberately no status (FR-CL-05).</summary>
public sealed record CollectionPaymentRow(
    Guid PaymentId,
    string ReceiptNo,
    Guid StudentId,
    string StudentName,
    string RegistrationNo,
    long Amount,
    DateTimeOffset ReceivedAt,
    string Method,
    string? TransactionId,
    string? CashierName);

/// <summary>A reversal made on the report's day of a payment taken at this branch (any day).</summary>
public sealed record CollectionReversalRow(
    Guid ReversalId,
    Guid PaymentId,
    string ReceiptNo,
    Guid StudentId,
    string StudentName,
    string RegistrationNo,
    long Amount,
    string Reason,
    DateTimeOffset ReversedAt,
    DateTimeOffset PaymentReceivedAt,
    string ReversingBranchName,
    string Method,
    string? CashierName);

/// <summary>
/// One payment method's share of the day (EX-03): what came in, what was reversed (by the original
/// payment's method) and the net. Only methods with activity are listed, Cash first.
/// </summary>
public sealed record CollectionMethodTotal(string Method, int PaymentCount, long Collected, long Reversed, long Net);

/// <summary>
/// The day's totals. <see cref="NetCash"/> keeps its original meaning (net of every method) for
/// clients written before EX-03; <see cref="ByMethod"/> splits it.
/// </summary>
public sealed record CollectionSummary(
    int PaymentCount,
    long GrossCollected,
    int ReversalCount,
    long TotalReversed,
    long NetCash,
    IReadOnlyList<CollectionMethodTotal> ByMethod);

/// <summary><c>GET /branches/{id}/collections?date=</c> (FR-CL-01..04).</summary>
public sealed record CollectionReportResponse(
    Guid BranchId,
    string BranchName,
    string BranchCode,
    DateOnly Date,
    CollectionSummary Summary,
    IReadOnlyList<CollectionPaymentRow> Payments,
    IReadOnlyList<CollectionReversalRow> Reversals);

/// <summary>
/// The daily collection report for one branch and one Dhaka date (BR-09, BR-13). Payments count on
/// the Dhaka date of <c>received_at</c> under the branch that took them; reversals count on the
/// Dhaka date they were made under the <b>original payment's</b> branch. Every row is a fact that
/// happened on that day, so a later reversal never changes an older day's report (FR-CL-05).
/// </summary>
public sealed class GetCollectionReportHandler(IAppDbContext db, TimeProvider clock) : IHandler
{
    public const string DateFormat = ReportDates.Format;

    public async Task<CollectionReportResponse> HandleAsync(Guid branchId, string? date, CancellationToken ct)
    {
        var day = ParseDate(date, clock);

        var branch = await db.Branches.AsNoTracking()
            .Where(b => b.Id == branchId)
            .Select(b => new { b.Name, b.Code })
            .FirstOrDefaultAsync(ct).ConfigureAwait(false)
            ?? throw BranchErrors.NotFound(branchId);

        var (start, end) = DhakaTime.DayRangeUtc(day);

        var payments = await (
                from p in db.Payments.AsNoTracking()
                join s in db.Students on p.StudentId equals s.Id
                where p.BranchId == branchId && p.ReceivedAt >= start && p.ReceivedAt < end
                orderby p.ReceivedAt, p.Serial
                select new CollectionPaymentRow(p.Id, p.ReceiptNo, s.Id, s.Name, s.RegistrationNo, p.Amount,
                    p.ReceivedAt, p.Method, p.TransactionId, p.CashierName))
            .ToListAsync(ct).ConfigureAwait(false);

        var reversals = await (
                from r in db.Reversals.AsNoTracking()
                join p in db.Payments on r.PaymentId equals p.Id
                join s in db.Students on r.StudentId equals s.Id
                join b in db.Branches on r.ReversingBranchId equals b.Id
                where r.PaymentBranchId == branchId && r.ReversedAt >= start && r.ReversedAt < end
                orderby r.ReversedAt, r.Id
                select new CollectionReversalRow(r.Id, p.Id, p.ReceiptNo, s.Id, s.Name, s.RegistrationNo, r.Amount,
                    r.Reason, r.ReversedAt, p.ReceivedAt, b.Name, p.Method, r.CashierName))
            .ToListAsync(ct).ConfigureAwait(false);

        // One day at one branch is at most a few hundred rows, already loaded: summing them here
        // gives the same totals as SQL without two more round trips.
        var gross = payments.Sum(p => p.Amount);
        var reversed = reversals.Sum(r => r.Amount);
        var summary = new CollectionSummary(payments.Count, gross, reversals.Count, reversed, gross - reversed,
            ByMethod(payments, reversals));

        return new CollectionReportResponse(branchId, branch.Name, BranchCode.Format(branch.Code), day, summary,
            payments, reversals);
    }

    private static List<CollectionMethodTotal> ByMethod(List<CollectionPaymentRow> payments,
        List<CollectionReversalRow> reversals) =>
        [.. PaymentMethod.All
            .Select(m =>
            {
                var taken = payments.Where(p => p.Method == m).ToList();
                var collected = taken.Sum(p => p.Amount);
                var back = reversals.Where(r => r.Method == m).Sum(r => r.Amount);
                return new CollectionMethodTotal(m, taken.Count, collected, back, collected - back);
            })
            .Where(t => t.PaymentCount > 0 || t.Reversed > 0)];

    /// <summary>Strict <c>YYYY-MM-DD</c>; no date means today in Dhaka (FR-CL-06).</summary>
    public static DateOnly ParseDate(string? date, TimeProvider clock) =>
        ReportDates.ParseOptional(date, "date") ?? DhakaTime.Today(clock);
}
