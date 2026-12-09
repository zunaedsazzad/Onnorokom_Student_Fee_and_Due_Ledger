namespace FeeLedger.Application.Common.Paging;

/// <summary>
/// 1-based page request. Out-of-range values are clamped rather than rejected so a stale UI link
/// never errors (FR-SL-04: default 20 per page).
/// </summary>
public sealed record PageRequest
{
    public const int DefaultSize = 20;
    public const int MaxSize = 100;
    private const int MaxPage = 1_000_000;

    public PageRequest(int? page = null, int? size = null)
    {
        Page = Math.Clamp(page ?? 1, 1, MaxPage);
        Size = Math.Clamp(size ?? DefaultSize, 1, MaxSize);
    }

    public int Page { get; }

    public int Size { get; }

    public int Skip => (Page - 1) * Size;
}
