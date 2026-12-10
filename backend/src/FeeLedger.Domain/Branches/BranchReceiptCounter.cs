namespace FeeLedger.Domain.Branches;

/// <summary>
/// The last receipt serial issued by a branch. Payments take the next serial with a single locked
/// <c>UPDATE … RETURNING</c> in the payment transaction, so serials are gap-free per branch
/// (FR-RC-03, BR-12). Never a DB sequence or Redis INCR: those leave gaps on rollback.
/// </summary>
public sealed class BranchReceiptCounter
{
    /// <summary>Receipt numbers carry a 7-digit serial.</summary>
    public const long MaxSerial = 9_999_999;

    private BranchReceiptCounter() { } // EF Core

    internal BranchReceiptCounter(Guid branchId) => BranchId = branchId;

    public Guid BranchId { get; private set; }

    public long LastSerial { get; private set; }
}
