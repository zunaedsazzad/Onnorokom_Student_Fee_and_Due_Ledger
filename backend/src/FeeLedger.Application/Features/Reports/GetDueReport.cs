using FeeLedger.Application.Common;
using FeeLedger.Application.Common.Abstractions;
using FeeLedger.Application.Features.Branches;
using FeeLedger.Domain.Branches;
using FeeLedger.Domain.Time;
using Microsoft.EntityFrameworkCore;

namespace FeeLedger.Application.Features.Reports;

/// <summary>One program's line on the due report (FR-DR-02).</summary>
public sealed record DueReportRow(
    Guid ProgramId,
    string Name,
    int Students,
    long Payable,
    long Paid,
    long Due,
    int StudentsWithDue);

public sealed record DueReportTotals(int Students, long Payable, long Paid, long Due, int StudentsWithDue);

/// <summary><c>GET /branches/{id}/due-report[?asOf=]</c>.</summary>
public sealed record DueReportResponse(
    Guid BranchId,
    string BranchName,
    string BranchCode,
    DateOnly? AsOf,
    IReadOnlyList<DueReportRow> Programs,
    DueReportTotals Totals);

/// <summary>
/// What the students admitted at one branch still owe, by program (FR-DR-01..04). The admission
/// branch owns the due, and payments taken at any branch count against it (FR-DR-03).
/// <list type="bullet">
/// <item>No <c>asOf</c>: the current state, from each student's stored <c>paid_amount</c>.</item>
/// <item>With <c>asOf</c>: as at the end of that Dhaka day. Students admitted before then; paid is
/// payments <b>received</b> before then minus reversals made before then. A backdated payment
/// therefore counts on its business date, even if it was entered later (D-55).</item>
/// </list>
/// </summary>
public sealed class GetDueReportHandler(IAppDbContext db) : IHandler
{
    private sealed record StudentLine(Guid ProgramId, long Payable, long Paid);

    public async Task<DueReportResponse> HandleAsync(Guid branchId, string? asOf, CancellationToken ct)
    {
        var day = ReportDates.ParseOptional(asOf, "asOf");

        var branch = await db.Branches.AsNoTracking()
            .Where(b => b.Id == branchId)
            .Select(b => new { b.Name, b.Code })
            .FirstOrDefaultAsync(ct).ConfigureAwait(false)
            ?? throw BranchErrors.NotFound(branchId);

        var students = db.Students.AsNoTracking().Where(s => s.AdmissionBranchId == branchId);
        List<StudentLine> lines;
        if (day is { } d)
        {
            var end = DhakaTime.DayRangeUtc(d).EndUtc;
            lines = await students
                .Where(s => s.AdmittedAt < end)
                .Select(s => new StudentLine(s.ProgramId, s.TotalPayable,
                    (db.Payments.Where(p => p.StudentId == s.Id && p.ReceivedAt < end).Sum(p => (long?)p.Amount) ?? 0)
                    - (db.Reversals.Where(r => r.StudentId == s.Id && r.ReversedAt < end).Sum(r => (long?)r.Amount) ?? 0)))
                .ToListAsync(ct).ConfigureAwait(false);
        }
        else
        {
            lines = await students
                .Select(s => new StudentLine(s.ProgramId, s.TotalPayable, s.PaidAmount))
                .ToListAsync(ct).ConfigureAwait(false);
        }

        var programIds = lines.Select(l => l.ProgramId).Distinct().ToList();
        var names = await db.Programs.AsNoTracking()
            .Where(p => programIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, p => p.Name, ct).ConfigureAwait(false);

        // One branch has at most a few thousand students: one row each is cheap to group here, and
        // the same code serves both modes.
        var rows = lines
            .GroupBy(l => l.ProgramId)
            .Select(g => new DueReportRow(g.Key, names[g.Key], g.Count(), g.Sum(l => l.Payable), g.Sum(l => l.Paid),
                g.Sum(l => l.Payable - l.Paid), g.Count(l => l.Payable > l.Paid)))
            .OrderBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
        var totals = new DueReportTotals(rows.Sum(r => r.Students), rows.Sum(r => r.Payable), rows.Sum(r => r.Paid),
            rows.Sum(r => r.Due), rows.Sum(r => r.StudentsWithDue));

        return new DueReportResponse(branchId, branch.Name, BranchCode.Format(branch.Code), day, rows, totals);
    }
}
