using Microsoft.EntityFrameworkCore;

namespace FeeLedger.Application.Common.Paging;

/// <summary>Paged response envelope: <c>{ items, page, size, totalItems, totalPages }</c>.</summary>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int Size, long TotalItems)
{
    public int TotalPages => TotalItems == 0 ? 0 : (int)((TotalItems + Size - 1) / Size);
}

public static class PagingExtensions
{
    public static async Task<PagedResult<T>> ToPagedResultAsync<T>(this IQueryable<T> query, PageRequest page,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(page);
        var total = await query.LongCountAsync(cancellationToken).ConfigureAwait(false);
        var items = await query.Skip(page.Skip).Take(page.Size).ToListAsync(cancellationToken).ConfigureAwait(false);
        return new PagedResult<T>(items, page.Page, page.Size, total);
    }
}
