using Zebda.Admin.Auth;

namespace Zebda.Admin.Tests;

/// <summary>S1: expired admin sessions and their refresh locks do not accumulate in memory.</summary>
public sealed class AdminSessionStoreTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 10, 10, 0, 0, TimeSpan.Zero);

    private readonly MutableTime _time = new(Start);

    private static AdminSession Session(string id, DateTimeOffset refreshExpiresAt) =>
        new(id, Guid.NewGuid(), "access-" + id, refreshExpiresAt.AddMinutes(-15), "refresh-" + id, refreshExpiresAt);

    [Fact]
    public void Get_ReturnsALiveSession()
    {
        var store = new InMemoryAdminSessionStore(_time);
        store.Set(Session("a", Start.AddMinutes(30)));

        store.Get("a").ShouldNotBeNull();
    }

    [Fact]
    public void Get_EvictsASessionWhoseRefreshTokenExpired()
    {
        var store = new InMemoryAdminSessionStore(_time);
        store.Set(Session("a", Start.AddMinutes(30)));

        _time.Now = Start.AddMinutes(30);

        store.Get("a").ShouldBeNull();
        store.Count.ShouldBe(0);
    }

    [Fact]
    public void EvictExpired_RemovesOnlyExpiredSessions_AndTheirLocks()
    {
        var store = new InMemoryAdminSessionStore(_time);
        store.Set(Session("old", Start.AddMinutes(10)));
        store.Set(Session("live", Start.AddHours(1)));
        var oldLock = store.GetRefreshLock("old");
        var liveLock = store.GetRefreshLock("live");
        _time.Now = Start.AddMinutes(20);

        store.EvictExpired().ShouldBe(1);

        store.Count.ShouldBe(1);
        store.Get("live").ShouldNotBeNull();
        store.GetRefreshLock("live").ShouldBeSameAs(liveLock);
        store.GetRefreshLock("old").ShouldNotBeSameAs(oldLock);
    }

    [Fact]
    public void Set_SweepsAbandonedSessions_AtMostOncePerInterval()
    {
        var store = new InMemoryAdminSessionStore(_time);
        store.Set(Session("abandoned", Start.AddMinutes(1)));

        _time.Now = Start.AddMinutes(2);
        store.Set(Session("b", Start.AddHours(1)));
        store.Count.ShouldBe(2); // the first Set already swept; the next sweep is due after the interval

        _time.Now = Start + InMemoryAdminSessionStore.SweepInterval;
        store.Set(Session("c", Start.AddHours(1)));
        store.Count.ShouldBe(2);
        store.Get("b").ShouldNotBeNull();
        store.Get("c").ShouldNotBeNull();
    }

    private sealed class MutableTime(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
