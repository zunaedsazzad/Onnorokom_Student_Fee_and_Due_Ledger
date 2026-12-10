using System.Globalization;
using FeeLedger.Application.Common;
using FeeLedger.Application.Common.Abstractions;
using FeeLedger.Application.Common.Errors;
using FeeLedger.Application.Features.Branches;
using FeeLedger.Domain.Branches;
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
    DateTimeOffset ReceivedAt);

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
    string ReversingBranchName);

public sealed record CollectionSummary(
    int PaymentCount,
    long GrossCollected,
    int ReversalCount,
    long TotalReversed,
    long NetCash);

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
    public const string DateFormat = "yyyy-MM-dd";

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
                    p.ReceivedAt))
            .ToListAsync(ct).ConfigureAwait(false);

        var reversals = await (
                from r in db.Reversals.AsNoTracking()
                join p in db.Payments on r.PaymentId equals p.Id
                join s in db.Students on r.StudentId equals s.Id
                join b in db.Branches on r.ReversingBranchId equals b.Id
                where r.PaymentBranchId == branchId && r.ReversedAt >= start && r.ReversedAt < end
                orderby r.ReversedAt, r.Id
                select new CollectionReversalRow(r.Id, p.Id, p.ReceiptNo, s.Id, s.Name, s.RegistrationNo, r.Amount,
                    r.Reason, r.ReversedAt, p.ReceivedAt, b.Name))
            .ToListAsync(ct).ConfigureAwait(false);

        // One day at one branch is at most a few hundred rows, already loaded: summing them here
        // gives the same totals as SQL without two more round trips.
        var gross = payments.Sum(p => p.Amount);
        var reversed = reversals.Sum(r => r.Amount);
        var summary = new CollectionSummary(payments.Count, gross, reversals.Count, reversed, gross - reversed);

        return new CollectionReportResponse(branchId, branch.Name, BranchCode.Format(branch.Code), day, summary,
            payments, reversals);
    }

    /// <summary>Strict <c>YYYY-MM-DD</c>; no date means today in Dhaka (FR-CL-06).</summary>
    public static DateOnly ParseDate(string? date, TimeProvider clock)
    {
        if (string.IsNullOrWhiteSpace(date))
        {
            return DhakaTime.Today(clock);
        }

        if (DateOnly.TryParseExact(date, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
        {
            return day;
        }

        const string message = "Date must be a real calendar date written as YYYY-MM-DD, for example 2026-12-10.";
        throw new BadRequestException(message, ErrorCodes.InvalidDate,
            new Dictionary<string, string[]>(StringComparer.Ordinal) { ["date"] = [message] });
    }
}
