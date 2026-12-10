using FeeLedger.Application.Common;
using FeeLedger.Application.Common.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace FeeLedger.Application.Features.Programs;

/// <summary>
/// <c>GET /programs</c>: every program with its courses and current fees, ordered by name (FR-PG-03).
/// Read by the Setup and Admission screens, so it is cached; fee changes invalidate it.
/// </summary>
public sealed class ListProgramsHandler(IAppDbContext db, ICacheService cache) : IHandler
{
    public static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(10);

    public Task<List<ProgramResponse>> HandleAsync(CancellationToken ct) =>
        cache.GetOrSetAsync(CacheKeys.Programs, async token =>
        {
            var programs = await db.Programs.AsNoTracking()
                .Include(p => p.Courses)
                .OrderBy(p => p.Name)
                .ToListAsync(token).ConfigureAwait(false);
            return programs.ConvertAll(ProgramResponse.From);
        }, CacheTtl, ct);
}

/// <summary><c>GET /programs/{id}</c> (the <c>Location</c> of a created program).</summary>
public sealed class GetProgramHandler(IAppDbContext db) : IHandler
{
    public async Task<ProgramResponse> HandleAsync(Guid id, CancellationToken ct)
    {
        var program = await db.Programs.AsNoTracking().Include(p => p.Courses)
            .FirstOrDefaultAsync(p => p.Id == id, ct).ConfigureAwait(false)
            ?? throw ProgramErrors.NotFound(id);
        return ProgramResponse.From(program);
    }
}
