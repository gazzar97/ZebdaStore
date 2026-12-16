namespace Zebda.Application.Abstractions;

/// <summary>Outcome of trying to start an idempotent request.</summary>
public enum IdempotencyBeginStatus
{
    /// <summary>The key was new (or a stale marker was taken over); the caller must run the request and then complete or abandon it.</summary>
    Started,

    /// <summary>The same request already completed; replay the stored response.</summary>
    Completed,

    /// <summary>The same key is still being processed by another request.</summary>
    InProgress,

    /// <summary>The key was used before with a different request.</summary>
    RequestMismatch,
}

/// <summary>Result of <see cref="IIdempotencyStore.TryBeginAsync"/>.</summary>
/// <param name="Token">
/// Only with <see cref="IdempotencyBeginStatus.Started"/>: the row's <c>created_at</c> written by this request (insert or
/// takeover). <see cref="IIdempotencyStore.CompleteAsync"/> and <see cref="IIdempotencyStore.AbandonAsync"/> match it, so a
/// late original request can never overwrite or delete the row of a request that took it over (P3 F3 edge).
/// </param>
public sealed record IdempotencyBeginResult(
    IdempotencyBeginStatus Status,
    int? ResponseStatus = null,
    string? ResponseBody = null,
    DateTimeOffset? Token = null);

/// <summary>Persistence for <c>Idempotency-Key</c> handling (table <c>platform.idempotency_keys</c>).</summary>
public interface IIdempotencyStore
{
    Task<IdempotencyBeginResult> TryBeginAsync(string scope, string key, string requestHash, CancellationToken cancellationToken);

    /// <summary>Stores the response on the row this request owns (<paramref name="token"/> = its <c>created_at</c>); a no-op if it was taken over.</summary>
    Task CompleteAsync(string scope, string key, DateTimeOffset token, int responseStatus, string? responseBody, CancellationToken cancellationToken);

    /// <summary>
    /// Removes this request's in-progress marker so the client can retry (used when the request failed unexpectedly); a
    /// no-op if another request took the row over.
    /// </summary>
    Task AbandonAsync(string scope, string key, DateTimeOffset token, CancellationToken cancellationToken);
}
