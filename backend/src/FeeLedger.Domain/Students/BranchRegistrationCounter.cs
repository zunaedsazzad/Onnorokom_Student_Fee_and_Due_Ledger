namespace FeeLedger.Domain.Students;

/// <summary>
/// The last registration serial a branch issued in a Dhaka calendar year (FR-AD-09). The row is
/// created on the first admission of the year and incremented with one <c>INSERT … ON CONFLICT
/// DO UPDATE … RETURNING</c> inside the admission transaction, so serials are gap-free and two
/// simultaneous admissions at one branch can never get the same number.
/// </summary>
public sealed class BranchRegistrationCounter
{
    private BranchRegistrationCounter() { } // EF Core

    public Guid BranchId { get; private set; }

    /// <summary>Four-digit Dhaka year.</summary>
    public short Year { get; private set; }

    public int LastSerial { get; private set; }
}
