using FeeLedger.Application.Common;
using FeeLedger.Application.Common.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace FeeLedger.Application.Features.Students;

/// <summary>
/// <c>GET /students/{id}</c>: the full ledger (FR-SD-01..03). Payments are listed in the order they
/// were recorded, newest first, each marked Active or Reversed; reversals newest first.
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

        var payments = await (
                from p in db.Payments.AsNoTracking()
                join b in db.Branches on p.BranchId equals b.Id
                where p.StudentId == id
                orderby p.RecordedAt descending, p.ReceivedAt descending, p.Id descending
                select new LedgerPaymentResponse(p.Id, p.ReceiptNo, p.Amount, p.ReceivedAt, p.RecordedAt, p.BranchId,
                    b.Name, db.Reversals.Any(r => r.PaymentId == p.Id) ? PaymentStatus.Reversed : PaymentStatus.Active,
                    p.DueAfter, p.Method, p.TransactionId, p.CashierName))
            .ToListAsync(ct).ConfigureAwait(false);

        var reversals = await (
                from r in db.Reversals.AsNoTracking()
                join p in db.Payments on r.PaymentId equals p.Id
                join b in db.Branches on r.ReversingBranchId equals b.Id
                where r.StudentId == id
                orderby r.ReversedAt descending, r.Id descending
                select new LedgerReversalResponse(r.Id, r.PaymentId, p.ReceiptNo, r.Amount, r.Reason, r.ReversedAt,
                    r.ReversingBranchId, b.Name, r.DueAfter, r.CashierName))
            .ToListAsync(ct).ConfigureAwait(false);

        return new StudentLedgerResponse(StudentResponse.From(student, names.Program, names.Branch), payments, reversals);
    }
}
