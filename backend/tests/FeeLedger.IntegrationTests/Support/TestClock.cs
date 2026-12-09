namespace FeeLedger.IntegrationTests.Support;

/// <summary>
/// Settable clock for the API under test. Unlike the library FakeTimeProvider, it can move backwards,
/// which day-boundary tests need. Only wall-clock time is faked; timers and timestamps stay real.
/// </summary>
public sealed class TestClock(DateTimeOffset utcNow) : TimeProvider
{
    private long _utcTicks = utcNow.UtcTicks;

    public override DateTimeOffset GetUtcNow() => new(Interlocked.Read(ref _utcTicks), TimeSpan.Zero);

    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

    public void Set(DateTimeOffset instant) => Interlocked.Exchange(ref _utcTicks, instant.UtcTicks);

    public void Advance(TimeSpan delta) => Interlocked.Add(ref _utcTicks, delta.Ticks);
}
