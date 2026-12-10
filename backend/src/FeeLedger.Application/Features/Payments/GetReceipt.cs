using FeeLedger.Application.Common;
using FeeLedger.Application.Common.Abstractions;
using FeeLedger.Application.Features.Students;
using FeeLedger.Domain.Branches;
using Microsoft.EntityFrameworkCore;

namespace FeeLedger.Application.Features.Payments;

/// <summary><c>GET /payments/{id}</c>: the data for a printable receipt (FR-RC-05).</summary>
public sealed class GetReceiptHandler(IAppDbContext db) : IHandler
{
    public async Task<ReceiptResponse> HandleAsync(Guid id, CancellationToken ct)
    {
        var row = await (
                from p in db.Payments.AsNoTracking()
                join s in db.Students on p.StudentId equals s.Id
                join pr in db.Programs on s.ProgramId equals pr.Id
                join b in db.Branches on p.BranchId equals b.Id
                where p.Id == id
                select new
                {
                    p.Id, p.ReceiptNo, p.Amount, p.ReceivedAt, p.RecordedAt, p.DueAfter,
                    StudentId = s.Id, StudentName = s.Name, s.RegistrationNo,
                    ProgramName = pr.Name, BranchId = b.Id, BranchName = b.Name, BranchCode = b.Code,
                })
            .FirstOrDefaultAsync(ct).ConfigureAwait(false)
            ?? throw PaymentErrors.NotFound(id);

        // Reversals arrive in P7; until then every payment is active.
        return new ReceiptResponse(row.Id, row.ReceiptNo, row.Amount, row.ReceivedAt, row.RecordedAt, row.DueAfter,
            PaymentStatus.Active, row.StudentId, row.StudentName, row.RegistrationNo, row.ProgramName, row.BranchId,
            row.BranchName, BranchCode.Format(row.BranchCode));
    }
}
