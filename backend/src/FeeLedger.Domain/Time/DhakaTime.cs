namespace FeeLedger.Domain.Time;

/// <summary>
/// Business-day helpers for Asia/Dhaka (BR-09). Timestamps are stored in UTC; a "day" is always a
/// calendar day in Dhaka, independent of the server's own time zone.
/// </summary>
public static class DhakaTime
{
    /// <summary>Bangladesh has used a fixed UTC+6 offset with no DST since 2009.</summary>
    public static readonly TimeSpan Offset = TimeSpan.FromHours(6);

    public static readonly TimeZoneInfo Zone = ResolveZone();

    /// <summary>Converts a UTC instant to Dhaka local time (with +06:00 offset).</summary>
    public static DateTimeOffset ToDhaka(DateTimeOffset instant) => TimeZoneInfo.ConvertTime(instant, Zone);

    /// <summary>The Dhaka calendar date an instant falls on.</summary>
    public static DateOnly DateOf(DateTimeOffset instant) => DateOnly.FromDateTime(ToDhaka(instant).DateTime);

    /// <summary>Today's date in Dhaka according to <paramref name="timeProvider"/>.</summary>
    public static DateOnly Today(TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        return DateOf(timeProvider.GetUtcNow());
    }

    /// <summary>
    /// Half-open UTC range <c>[start, end)</c> covering the given Dhaka calendar day.
    /// Use it for range queries against <c>timestamptz</c> columns so indexes stay usable.
    /// </summary>
    public static (DateTimeOffset StartUtc, DateTimeOffset EndUtc) DayRangeUtc(DateOnly dhakaDate)
    {
        var startLocal = new DateTimeOffset(dhakaDate.ToDateTime(TimeOnly.MinValue), Offset);
        var startUtc = startLocal.ToUniversalTime();
        return (startUtc, startUtc.AddDays(1));
    }

    private static TimeZoneInfo ResolveZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Asia/Dhaka");
        }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            // Minimal containers may ship without tzdata; the offset is fixed so a custom zone is exact.
            return TimeZoneInfo.CreateCustomTimeZone("Asia/Dhaka", Offset, "Asia/Dhaka", "Bangladesh Standard Time");
        }
    }
}
