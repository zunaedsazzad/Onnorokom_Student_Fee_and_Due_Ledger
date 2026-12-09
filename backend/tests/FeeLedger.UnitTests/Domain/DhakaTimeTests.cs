using FeeLedger.Domain.Time;

namespace FeeLedger.UnitTests.Domain;

public class DhakaTimeTests
{
    [Fact]
    public void DateOf_just_after_midnight_in_Dhaka_counts_on_the_Dhaka_date()
    {
        // BR-09: 2026-12-10 00:30 Dhaka = 2026-12-09 18:30 UTC, counted on 10 Dec.
        var instant = new DateTimeOffset(2026, 12, 9, 18, 30, 0, TimeSpan.Zero);

        Assert.Equal(new DateOnly(2026, 12, 10), DhakaTime.DateOf(instant));
    }

    [Fact]
    public void DateOf_just_before_midnight_in_Dhaka_stays_on_that_day()
    {
        var instant = new DateTimeOffset(2026, 12, 10, 17, 59, 59, TimeSpan.Zero);

        Assert.Equal(new DateOnly(2026, 12, 10), DhakaTime.DateOf(instant));
    }

    [Fact]
    public void DayRangeUtc_is_half_open_and_24_hours()
    {
        var (start, end) = DhakaTime.DayRangeUtc(new DateOnly(2026, 12, 10));

        Assert.Equal(new DateTimeOffset(2026, 12, 9, 18, 0, 0, TimeSpan.Zero), start);
        Assert.Equal(new DateTimeOffset(2026, 12, 10, 18, 0, 0, TimeSpan.Zero), end);
    }

    [Fact]
    public void ToDhaka_uses_plus_six_offset()
    {
        var local = DhakaTime.ToDhaka(new DateTimeOffset(2026, 12, 10, 5, 30, 0, TimeSpan.Zero));

        Assert.Equal(TimeSpan.FromHours(6), local.Offset);
        Assert.Equal(11, local.Hour);
    }
}
