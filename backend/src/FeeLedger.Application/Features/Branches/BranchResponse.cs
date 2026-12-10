using FeeLedger.Domain.Branches;

namespace FeeLedger.Application.Features.Branches;

/// <summary>A branch as the API returns it; <see cref="Code"/> is always 3 digits ("001").</summary>
public sealed record BranchResponse(Guid Id, string Name, string Code, DateTimeOffset CreatedAt)
{
    public static BranchResponse From(Branch branch)
    {
        ArgumentNullException.ThrowIfNull(branch);
        return new(branch.Id, branch.Name, BranchCode.Format(branch.Code), branch.CreatedAt);
    }
}
