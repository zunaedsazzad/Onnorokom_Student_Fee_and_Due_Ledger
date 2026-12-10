using FeeLedger.Application.Common;
using FeeLedger.Application.Common.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace FeeLedger.Application.Features.Branches;

/// <summary>
/// <c>GET /branches</c>, ordered by code. Read on every page load (the branch dropdown), so it is
/// cached in Redis; Redis being down only makes it slower (NFR-05).
/// </summary>
public sealed class ListBranchesHandler(IAppDbContext db, ICacheService cache) : IHandler
{
    public static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(10);

    public Task<List<BranchResponse>> HandleAsync(CancellationToken ct) =>
        cache.GetOrSetAsync(CacheKeys.Branches, async token =>
        {
            var branches = await db.Branches.AsNoTracking().OrderBy(b => b.Code).ToListAsync(token).ConfigureAwait(false);
            return branches.ConvertAll(BranchResponse.From);
        }, CacheTtl, ct);
}

/// <summary><c>GET /branches/{id}</c> (the <c>Location</c> of a created branch).</summary>
public sealed class GetBranchHandler(IAppDbContext db) : IHandler
{
    public async Task<BranchResponse> HandleAsync(Guid id, CancellationToken ct)
    {
        var branch = await db.Branches.AsNoTracking().FirstOrDefaultAsync(b => b.Id == id, ct).ConfigureAwait(false)
            ?? throw BranchErrors.NotFound(id);
        return BranchResponse.From(branch);
    }
}
