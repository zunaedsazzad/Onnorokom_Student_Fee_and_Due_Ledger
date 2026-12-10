using FeeLedger.Application.Common.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace FeeLedger.Infrastructure.Persistence;

/// <summary>
/// All locking SQL for money writes lives here (D-04). Lock order is fixed: the student row first,
/// then the branch's receipt counter. Both locks are held until the transaction ends.
/// </summary>
internal sealed class LedgerLocks(FeeLedgerDbContext db) : ILedgerLocks
{
    public async Task<bool> LockStudentAsync(Guid studentId, CancellationToken cancellationToken)
    {
        EnsureTransaction();
        var locked = await db.Database.SqlQuery<Guid>($"""
            SELECT id AS "Value" FROM students WHERE id = {studentId} FOR UPDATE
            """).ToListAsync(cancellationToken).ConfigureAwait(false);
        return locked.Count == 1;
    }

    public async Task<long?> NextReceiptSerialAsync(Guid branchId, CancellationToken cancellationToken)
    {
        EnsureTransaction();
        var serials = await db.Database.SqlQuery<long>($"""
            UPDATE branch_receipt_counters SET last_serial = last_serial + 1
            WHERE branch_id = {branchId}
            RETURNING last_serial AS "Value"
            """).ToListAsync(cancellationToken).ConfigureAwait(false);
        return serials.Count == 1 ? serials[0] : null;
    }

    private void EnsureTransaction()
    {
        if (db.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Ledger locks must be taken inside a transaction; outside one they are released at once.");
        }
    }
}
