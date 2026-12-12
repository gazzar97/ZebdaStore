namespace Zebda.Api.IntegrationTests.Infrastructure;

/// <summary>
/// Real time plus an adjustable offset, or a frozen instant. Registered as the API's <see cref="TimeProvider"/> so
/// tests can travel forward (OTP windows, token expiry, retention jobs) or pin "now" exactly (sale-window boundaries)
/// while other tests keep seeing the current time.
/// </summary>
public sealed class TestClock : TimeProvider
{
    private long _offsetTicks;
    private long _frozenUtcTicks;

    public TimeSpan Offset => TimeSpan.FromTicks(Interlocked.Read(ref _offsetTicks));

    public override DateTimeOffset GetUtcNow()
    {
        var frozen = Interlocked.Read(ref _frozenUtcTicks);
        return (frozen == 0 ? base.GetUtcNow() : new DateTimeOffset(frozen, TimeSpan.Zero)) + Offset;
    }

    public void Advance(TimeSpan delta) => Interlocked.Add(ref _offsetTicks, delta.Ticks);

    /// <summary>Travels forward; disposing the scope returns to the current time.</summary>
    public IDisposable Travel(TimeSpan delta)
    {
        Advance(delta);
        return new Restore(this);
    }

    /// <summary>Stops the clock at <paramref name="utc"/>; disposing the scope returns to the current time.</summary>
    public IDisposable Freeze(DateTimeOffset utc)
    {
        Interlocked.Exchange(ref _offsetTicks, 0);
        Interlocked.Exchange(ref _frozenUtcTicks, utc.UtcTicks);
        return new Restore(this);
    }

    public void Reset()
    {
        Interlocked.Exchange(ref _offsetTicks, 0);
        Interlocked.Exchange(ref _frozenUtcTicks, 0);
    }

    private sealed class Restore(TestClock clock) : IDisposable
    {
        public void Dispose() => clock.Reset();
    }
}
