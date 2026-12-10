namespace FeeLedger.Application.Common.Abstractions;

/// <summary>
/// Hands out the next registration serial for a branch and year (FR-AD-09). Must be called inside
/// the admission transaction: the counter row stays locked until commit, so serials are gap-free
/// and unique even when two admissions at one branch run at the same moment.
/// </summary>
public interface IRegistrationSerialAllocator
{
    /// <summary>Returns 1 for the branch's first admission of <paramref name="year"/>, then 2, 3, …</summary>
    Task<int> NextAsync(Guid branchId, int year, CancellationToken cancellationToken);
}
