namespace FeeLedger.Application.Common.Abstractions;

/// <summary>
/// The row locks behind every money write (payments now, reversals in P7). Both methods must run
/// inside the caller's transaction, and always in this order: <b>student first, then the branch
/// counter</b>. Every writer takes them in the same order, so two cashiers can never deadlock.
/// </summary>
public interface ILedgerLocks
{
    /// <summary>
    /// <c>SELECT … FOR UPDATE</c> on the student row. Payments and reversals for one student queue
    /// here, across API instances, until the holder commits (NFR-01, BR-08).
    /// Returns <c>false</c> when the student does not exist.
    /// </summary>
    Task<bool> LockStudentAsync(Guid studentId, CancellationToken cancellationToken);

    /// <summary>
    /// <c>UPDATE branch_receipt_counters SET last_serial = last_serial + 1 … RETURNING</c>: the
    /// branch's next receipt serial. The row stays locked until commit; a rollback undoes the
    /// increment, so no serial is ever skipped (FR-RC-02, FR-RC-03).
    /// Returns <c>null</c> when the branch has no counter (it does not exist).
    /// </summary>
    Task<long?> NextReceiptSerialAsync(Guid branchId, CancellationToken cancellationToken);
}
