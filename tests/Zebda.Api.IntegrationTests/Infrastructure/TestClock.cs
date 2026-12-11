namespace Zebda.Api.IntegrationTests.Infrastructure;

/// <summary>
/// Real time plus an adjustable offset. Registered as the API's <see cref="TimeProvider"/> so tests can travel
/// forward (OTP windows, token expiry, retention jobs) while other tests keep seeing the current time.
/// </summary>
public sealed class TestClock : TimeProvider
{
    private long _offsetTicks;

    public TimeSpan Offset => TimeSpan.FromTicks(Interlocked.Read(ref _offsetTicks));

    public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + Offset;

    public void Advance(TimeSpan delta) => Interlocked.Add(ref _offsetTicks, delta.Ticks);

    /// <summary>Travels forward; disposing the scope returns to the current time.</summary>
    public IDisposable Travel(TimeSpan delta)
    {
        Advance(delta);
        return new Restore(this);
    }

    public void Reset() => Interlocked.Exchange(ref _offsetTicks, 0);

    private sealed class Restore(TestClock clock) : IDisposable
    {
        public void Dispose() => clock.Reset();
    }
}
