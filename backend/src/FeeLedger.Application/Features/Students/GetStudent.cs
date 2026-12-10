using FeeLedger.Application.Common;
using FeeLedger.Application.Common.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace FeeLedger.Application.Features.Students;

/// <summary>
/// <c>GET /students/{id}</c>: the full ledger (FR-SD-01..03). Payments and reversals are empty
/// lists until P6/P7 add those tables; the response shape is fixed now so the screen is built once.
/// </summary>
public sealed class GetStudentHandler(IAppDbContext db) : IHandler
{
    public async Task<StudentLedgerResponse> HandleAsync(Guid id, CancellationToken ct)
    {
        var student = await db.Students.AsNoTracking().Include(s => s.Courses)
            .FirstOrDefaultAsync(s => s.Id == id, ct).ConfigureAwait(false)
            ?? throw StudentErrors.NotFound(id);

        var names = await (
                from p in db.Programs
                from b in db.Branches
                where p.Id == student.ProgramId && b.Id == student.AdmissionBranchId
                select new { Program = p.Name, Branch = b.Name })
            .FirstAsync(ct).ConfigureAwait(false);

        return new StudentLedgerResponse(StudentResponse.From(student, names.Program, names.Branch), [], []);
    }
}
