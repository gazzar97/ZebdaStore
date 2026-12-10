namespace Zebda.Application.Abstractions;

/// <summary>Outcome of trying to start an idempotent request.</summary>
public enum IdempotencyBeginStatus
{
    /// <summary>The key was new; the caller must run the request and then complete or abandon it.</summary>
    Started,

    /// <summary>The same request already completed; replay the stored response.</summary>
    Completed,

    /// <summary>The same key is still being processed by another request.</summary>
    InProgress,

    /// <summary>The key was used before with a different request.</summary>
    RequestMismatch,
}

/// <summary>Result of <see cref="IIdempotencyStore.TryBeginAsync"/>.</summary>
public sealed record IdempotencyBeginResult(IdempotencyBeginStatus Status, int? ResponseStatus = null, string? ResponseBody = null);

/// <summary>Persistence for <c>Idempotency-Key</c> handling (table <c>platform.idempotency_keys</c>).</summary>
public interface IIdempotencyStore
{
    Task<IdempotencyBeginResult> TryBeginAsync(string scope, string key, string requestHash, CancellationToken cancellationToken);

    Task CompleteAsync(string scope, string key, int responseStatus, string? responseBody, CancellationToken cancellationToken);

    /// <summary>Removes an in-progress marker so the client can retry (used when the request failed unexpectedly).</summary>
    Task AbandonAsync(string scope, string key, CancellationToken cancellationToken);
}
