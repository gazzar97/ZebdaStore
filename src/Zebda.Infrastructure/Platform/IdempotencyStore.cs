using Microsoft.EntityFrameworkCore;
using Zebda.Application.Abstractions;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Platform;

/// <summary>EF Core implementation of <see cref="IIdempotencyStore"/> over <c>platform.idempotency_keys</c>.</summary>
internal sealed class IdempotencyStore(ZebdaDbContext dbContext, TimeProvider timeProvider) : IIdempotencyStore
{
    public async Task<IdempotencyBeginResult> TryBeginAsync(string scope, string key, string requestHash, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();

        // An expired key behaves like a new one.
        await dbContext.IdempotencyKeys
            .Where(r => r.Scope == scope && r.Key == key && r.ExpiresAt < now)
            .ExecuteDeleteAsync(cancellationToken);

        var expiresAt = now.Add(IdempotencyRecord.Lifetime);
        var inserted = await dbContext.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO platform.idempotency_keys (scope, key, request_hash, created_at, expires_at)
            VALUES ({scope}, {key}, {requestHash}, {now}, {expiresAt})
            ON CONFLICT (scope, key) DO NOTHING
            """,
            cancellationToken);

        if (inserted == 1)
        {
            return new IdempotencyBeginResult(IdempotencyBeginStatus.Started);
        }

        var existing = await dbContext.IdempotencyKeys
            .AsNoTracking()
            .SingleOrDefaultAsync(r => r.Scope == scope && r.Key == key, cancellationToken);

        if (existing is null)
        {
            // The conflicting row was abandoned in the meantime; the client may retry.
            return new IdempotencyBeginResult(IdempotencyBeginStatus.InProgress);
        }

        if (!string.Equals(existing.RequestHash, requestHash, StringComparison.Ordinal))
        {
            return new IdempotencyBeginResult(IdempotencyBeginStatus.RequestMismatch);
        }

        return existing.ResponseStatus is { } status
            ? new IdempotencyBeginResult(IdempotencyBeginStatus.Completed, status, existing.ResponseBody)
            : new IdempotencyBeginResult(IdempotencyBeginStatus.InProgress);
    }

    public Task CompleteAsync(string scope, string key, int responseStatus, string? responseBody, CancellationToken cancellationToken) =>
        dbContext.IdempotencyKeys
            .Where(r => r.Scope == scope && r.Key == key)
            .ExecuteUpdateAsync(
                s => s.SetProperty(r => r.ResponseStatus, responseStatus).SetProperty(r => r.ResponseBody, responseBody),
                cancellationToken);

    public Task AbandonAsync(string scope, string key, CancellationToken cancellationToken) =>
        dbContext.IdempotencyKeys
            .Where(r => r.Scope == scope && r.Key == key && r.ResponseStatus == null)
            .ExecuteDeleteAsync(cancellationToken);
}
