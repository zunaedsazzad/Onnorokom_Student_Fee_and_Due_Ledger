using FeeLedger.Application.Common;
using FeeLedger.Application.Common.Abstractions;
using FeeLedger.Application.Common.Paging;
using FeeLedger.Domain.Common;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace FeeLedger.Application.Features.Students;

/// <summary><c>GET /students</c> query string. Every part is optional.</summary>
public sealed record ListStudentsQuery(
    string? Q = null,
    Guid? BranchId = null,
    Guid? ProgramId = null,
    bool? HasDue = null,
    int? Page = null,
    int? Size = null,
    string? Sort = null,
    string? Format = null);

/// <summary>One row of the student list (FR-SL-01).</summary>
public sealed record StudentListItem(
    Guid Id,
    string RegistrationNo,
    string Name,
    string Mobile,
    Guid ProgramId,
    string ProgramName,
    Guid AdmissionBranchId,
    string AdmissionBranchName,
    long TotalPayable,
    long PaidAmount,
    long Due,
    DateTimeOffset AdmittedAt);

public static class StudentSort
{
    public const string Default = "name";

    /// <summary>A leading <c>-</c> means descending.</summary>
    public static readonly IReadOnlyList<string> Allowed =
        ["name", "-name", "due", "-due", "admittedAt", "-admittedAt"];
}

public sealed class ListStudentsQueryValidator : AbstractValidator<ListStudentsQuery>
{
    public const int MaxSearchLength = 100;

    public ListStudentsQueryValidator()
    {
        RuleFor(x => x.Q)
            .MaximumLength(MaxSearchLength).WithMessage($"Search can be at most {MaxSearchLength} characters.");
        RuleFor(x => x.Sort)
            .Must(sort => sort is null || StudentSort.Allowed.Contains(sort, StringComparer.Ordinal))
            .WithMessage($"Sort must be one of: {string.Join(", ", StudentSort.Allowed)}.");
        RuleFor(x => x.Format)
            .Must(f => f is null or "" or "json" or "csv").WithMessage("Format must be json or csv.");
    }
}

/// <summary>
/// Searchable, filterable, sorted and paged student list (FR-SL-01..05).
/// <list type="bullet">
/// <item><c>q</c> made only of digits (spaces, dashes and a leading + allowed) is a partial
/// <b>mobile</b> match; <c>+880…</c>/<c>880…</c> is read as <c>0…</c>. Anything else is a
/// case-insensitive partial <b>name</b> match. Both are <c>LIKE '%…%'</c> served by the trigram
/// indexes; <c>%</c>, <c>_</c> and <c>\</c> in the search are matched literally.</item>
/// <item>Every sort ends with the id, so paging is stable when names or dues are equal.</item>
/// </list>
/// </summary>
public sealed class ListStudentsHandler(IAppDbContext db) : IHandler
{
    /// <summary>A CSV export is the whole filtered list, up to this many rows (one branch's year is ≤ 99,999).</summary>
    public const int MaxExportRows = 100_000;

    public Task<PagedResult<StudentListItem>> HandleAsync(ListStudentsQuery query, CancellationToken ct) =>
        Rows(query).ToPagedResultAsync(new PageRequest(query.Page, query.Size), ct);

    /// <summary>Every row the filters match, in the list's order, for the CSV export (EX-12).</summary>
    public Task<List<StudentListItem>> ExportAsync(ListStudentsQuery query, CancellationToken ct) =>
        Rows(query).Take(MaxExportRows).ToListAsync(ct);

    private IQueryable<StudentListItem> Rows(ListStudentsQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        var students = db.Students.AsNoTracking();

        if (query.BranchId is { } branchId)
        {
            students = students.Where(s => s.AdmissionBranchId == branchId);
        }

        if (query.ProgramId is { } programId)
        {
            students = students.Where(s => s.ProgramId == programId);
        }

        if (query.HasDue is { } hasDue)
        {
            students = hasDue ? students.Where(s => s.Due > 0) : students.Where(s => s.Due == 0);
        }

        students = ApplySearch(students, query.Q);

        students = (query.Sort ?? StudentSort.Default) switch
        {
            "-name" => students.OrderByDescending(s => s.Name).ThenByDescending(s => s.Id),
            "due" => students.OrderBy(s => s.Due).ThenBy(s => s.Id),
            "-due" => students.OrderByDescending(s => s.Due).ThenBy(s => s.Id),
            "admittedAt" => students.OrderBy(s => s.AdmittedAt).ThenBy(s => s.Id),
            "-admittedAt" => students.OrderByDescending(s => s.AdmittedAt).ThenByDescending(s => s.Id),
            _ => students.OrderBy(s => s.Name).ThenBy(s => s.Id),
        };

        return
            from s in students
            join p in db.Programs on s.ProgramId equals p.Id
            join b in db.Branches on s.AdmissionBranchId equals b.Id
            select new StudentListItem(s.Id, s.RegistrationNo, s.Name, s.Mobile, s.ProgramId, p.Name,
                s.AdmissionBranchId, b.Name, s.TotalPayable, s.PaidAmount, s.Due, s.AdmittedAt);
    }

    private static IQueryable<Domain.Students.Student> ApplySearch(IQueryable<Domain.Students.Student> students, string? q)
    {
        var search = DisplayName.Normalize(q);
        if (search.Length == 0)
        {
            return students;
        }

        if (TryMobileDigits(search, out var digits))
        {
            var mobilePattern = $"%{digits}%"; // digits only: nothing to escape
            return students.Where(s => EF.Functions.Like(s.Mobile, mobilePattern));
        }

        var namePattern = $"%{EscapeLike(DisplayName.ComparisonKey(search))}%";
        // ToLower() becomes lower(name), the expression the trigram index is built on.
#pragma warning disable CA1304, CA1311, CA1862
        return students.Where(s => EF.Functions.Like(s.Name.ToLower(), namePattern, @"\"));
#pragma warning restore CA1304, CA1311, CA1862
    }

    private static bool TryMobileDigits(string search, out string digits)
    {
        digits = string.Empty;
        var body = search.StartsWith('+') ? search[1..] : search;
        if (body.Length == 0 || !body.All(c => char.IsAsciiDigit(c) || c is ' ' or '-'))
        {
            return false;
        }

        digits = new string(body.Where(char.IsAsciiDigit).ToArray());
        if (digits.Length == 0)
        {
            return false;
        }

        // "8801712…" (country code) is stored as "01712…".
        if (digits.StartsWith("880", StringComparison.Ordinal) && digits.Length > 3)
        {
            digits = digits[2..];
        }

        return true;
    }

    internal static string EscapeLike(string value) =>
        value.Replace(@"\", @"\\", StringComparison.Ordinal)
            .Replace("%", @"\%", StringComparison.Ordinal)
            .Replace("_", @"\_", StringComparison.Ordinal);
}
