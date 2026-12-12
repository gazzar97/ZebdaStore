using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Zebda.Application.Abstractions;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Platform;

/// <summary>EF Core implementation of <see cref="IIdempotencyStore"/> over <c>platform.idempotency_keys</c>.</summary>
/// <remarks>
/// A stale in-progress row (the process died before completing, D-047) is taken over by a request with the same hash
/// with one conditional <c>UPDATE</c>, so two takeovers cannot both win.
/// </remarks>
internal sealed class IdempotencyStore(ZebdaDbContext dbContext, TimeProvider timeProvider, IOptions<IdempotencyOptions> options)
    : IIdempotencyStore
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

        if (existing.ResponseStatus is null)
        {
            var staleBefore = now.AddSeconds(-options.Value.InProgressTimeoutSeconds);
            var takenOver = await dbContext.Database.ExecuteSqlAsync(
                $"""
                UPDATE platform.idempotency_keys SET created_at = {now}, expires_at = {expiresAt}
                WHERE scope = {scope} AND key = {key} AND response_status IS NULL
                  AND created_at < {staleBefore} AND request_hash = {requestHash}
                """,
                cancellationToken);
            if (takenOver == 1)
            {
                return new IdempotencyBeginResult(IdempotencyBeginStatus.Started);
            }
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
