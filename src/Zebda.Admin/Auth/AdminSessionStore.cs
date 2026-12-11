using System.Collections.Concurrent;

namespace Zebda.Admin.Auth;

/// <summary>API tokens of one signed-in admin; kept on the server only (D-032), never in the cookie.</summary>
public sealed record AdminSession(
    string SessionId,
    Guid AdminUserId,
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt);

/// <summary>Server-side session store keyed by the cookie's <c>sid</c> claim.</summary>
public interface IAdminSessionStore
{
    AdminSession? Get(string sessionId);

    void Set(AdminSession session);

    void Remove(string sessionId);

    /// <summary>Per-session lock used to refresh tokens once for concurrent calls.</summary>
    SemaphoreSlim GetRefreshLock(string sessionId);
}

/// <summary>
/// In-memory store for a single Admin instance (D-032: a redeploy signs staff out). Sessions whose refresh token has
/// expired can never be used again and are evicted (with their refresh lock) on read and by a sweep at most once per
/// <see cref="SweepInterval"/> when sessions are stored, so abandoned sessions do not accumulate.
/// </summary>
public sealed class InMemoryAdminSessionStore(TimeProvider timeProvider) : IAdminSessionStore
{
    public static readonly TimeSpan SweepInterval = TimeSpan.FromMinutes(5);

    private readonly ConcurrentDictionary<string, AdminSession> _sessions = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _locks = new(StringComparer.Ordinal);
    private long _nextSweepTicks;

    public int Count => _sessions.Count;

    public AdminSession? Get(string sessionId)
    {
        if (!_sessions.TryGetValue(sessionId, out var session))
        {
            return null;
        }

        if (IsExpired(session, timeProvider.GetUtcNow()))
        {
            Remove(sessionId);
            return null;
        }

        return session;
    }

    public void Set(AdminSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        _sessions[session.SessionId] = session;

        var now = timeProvider.GetUtcNow();
        var next = Interlocked.Read(ref _nextSweepTicks);
        if (now.UtcTicks >= next && Interlocked.CompareExchange(ref _nextSweepTicks, (now + SweepInterval).UtcTicks, next) == next)
        {
            EvictExpired();
        }
    }

    public void Remove(string sessionId)
    {
        _sessions.TryRemove(sessionId, out _);

        // Not disposed: a refresh that removes the session still holds (and releases) this lock. A SemaphoreSlim
        // whose AvailableWaitHandle is never used owns no unmanaged resources.
        _locks.TryRemove(sessionId, out _);
    }

    public SemaphoreSlim GetRefreshLock(string sessionId) => _locks.GetOrAdd(sessionId, _ => new SemaphoreSlim(1, 1));

    /// <summary>Removes every session whose refresh token has expired, and orphaned locks; returns the number of sessions removed.</summary>
    public int EvictExpired()
    {
        var now = timeProvider.GetUtcNow();
        var removed = 0;
        foreach (var (id, session) in _sessions)
        {
            if (IsExpired(session, now) && _sessions.TryRemove(new KeyValuePair<string, AdminSession>(id, session)))
            {
                _locks.TryRemove(id, out _);
                removed++;
            }
        }

        foreach (var id in _locks.Keys)
        {
            if (!_sessions.ContainsKey(id))
            {
                _locks.TryRemove(id, out _);
            }
        }

        return removed;
    }

    private static bool IsExpired(AdminSession session, DateTimeOffset now) => session.RefreshTokenExpiresAt <= now;
}
