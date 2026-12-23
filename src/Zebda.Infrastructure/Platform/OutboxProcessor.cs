using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Zebda.Application.Abstractions;
using Zebda.Domain.Common;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Platform;

/// <summary>
/// Dispatches due outbox rows, one row per transaction (<c>FOR UPDATE SKIP LOCKED</c>, multi-instance safe). Every
/// <see cref="IDomainEventHandler{TEvent}"/> of the event runs in its own DI scope, so with its own
/// <see cref="ZebdaDbContext"/>; a failing handler does not stop the others. If any handler failed, the row is retried
/// after <see cref="OutboxRetrySchedule"/> and all its handlers run again (they are idempotent).
/// </summary>
public sealed partial class OutboxProcessor(
    ZebdaDbContext dbContext,
    IServiceScopeFactory scopeFactory,
    DomainEventTypeRegistry typeRegistry,
    IOptions<OutboxOptions> options,
    TimeProvider timeProvider,
    ILogger<OutboxProcessor> logger)
{
    /// <summary>Oldest due row; parameters: max attempts, now. Served by <c>ix_outbox_messages_unprocessed</c>.</summary>
    internal const string ClaimSql =
        """
        SELECT * FROM platform.outbox_messages
        WHERE processed_at IS NULL AND attempts < {0} AND (next_attempt_at IS NULL OR next_attempt_at <= {1})
        ORDER BY occurred_at
        LIMIT 1
        FOR UPDATE SKIP LOCKED
        """;

    private const int MaxErrorLength = 2000;

    private delegate Task<List<HandlerFailure>> Dispatcher(OutboxProcessor processor, IDomainEvent domainEvent, CancellationToken cancellationToken);

    private static readonly ConcurrentDictionary<Type, Dispatcher> Dispatchers = new();

    /// <summary>
    /// Processes due rows until none is left or <c>Outbox:BatchSize</c> is reached; returns the number of rows claimed.
    /// When <paramref name="cancellationToken"/> is cancelled while a handler runs, the row keeps its state (no failed
    /// attempt) and <see cref="OperationCanceledException"/> is thrown.
    /// </summary>
    public async Task<int> ProcessBatchAsync(CancellationToken cancellationToken)
    {
        var claimed = 0;
        while (claimed < options.Value.BatchSize && await ProcessNextAsync(cancellationToken))
        {
            claimed++;
        }

        return claimed;
    }

    private async Task<bool> ProcessNextAsync(CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        var message = (await dbContext.OutboxMessages
            .FromSqlRaw(ClaimSql, options.Value.MaxAttempts, timeProvider.GetUtcNow())
            .ToListAsync(cancellationToken)).SingleOrDefault();
        if (message is null)
        {
            return false;
        }

        var failures = await DispatchAsync(message, cancellationToken);
        RecordOutcome(message, failures);

        // Every handler has finished: store the outcome even during a shutdown, or they would all run again.
        await dbContext.SaveChangesAsync(CancellationToken.None);
        await transaction.CommitAsync(CancellationToken.None);
        dbContext.ChangeTracker.Clear();

        if (failures.Count > 0 && message.Attempts >= options.Value.MaxAttempts)
        {
            LogGivenUp(logger, message.Id, message.Type, message.Attempts);
        }

        return true;
    }

    private void RecordOutcome(OutboxMessage message, List<HandlerFailure> failures)
    {
        var now = timeProvider.GetUtcNow();
        message.NextAttemptAt = null;
        if (failures.Count == 0)
        {
            message.ProcessedAt = now;
            message.LastError = null;
            return;
        }

        message.Attempts++;
        message.LastError = Describe(failures);
        if (message.Attempts < options.Value.MaxAttempts)
        {
            message.NextAttemptAt = now + OutboxRetrySchedule.DelayAfter(message.Attempts);
        }

        foreach (var failure in failures)
        {
            LogDispatchFailed(logger, failure.Exception, message.Id, message.Type, failure.Source, message.Attempts);
        }
    }

    private async Task<List<HandlerFailure>> DispatchAsync(OutboxMessage message, CancellationToken cancellationToken)
    {
        try
        {
            var eventType = typeRegistry.Resolve(message.Type)
                ?? throw new InvalidOperationException($"Unknown domain event type '{message.Type}'.");

            var domainEvent = JsonSerializer.Deserialize(message.Payload, eventType, OutboxJson.Options) as IDomainEvent
                ?? throw new InvalidOperationException($"Outbox message {message.Id} has an empty payload.");

            return await Dispatchers.GetOrAdd(eventType, CreateDispatcher)(this, domainEvent, cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            // The event could not be read, or its handlers could not be created.
            return [new HandlerFailure("Dispatch", ex)];
        }
    }

    private static Dispatcher CreateDispatcher(Type eventType) =>
        typeof(OutboxProcessor)
            .GetMethod(nameof(DispatchToHandlersAsync), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
            .MakeGenericMethod(eventType)
            .CreateDelegate<Dispatcher>();

    private async Task<List<HandlerFailure>> DispatchToHandlersAsync<TEvent>(IDomainEvent domainEvent, CancellationToken cancellationToken)
        where TEvent : IDomainEvent
    {
        List<string> handlers;
        await using (var scope = scopeFactory.CreateAsyncScope())
        {
            handlers = scope.ServiceProvider.GetServices<IDomainEventHandler<TEvent>>().Select(h => h.GetType().Name).ToList();
        }

        var failures = new List<HandlerFailure>();
        for (var index = 0; index < handlers.Count; index++)
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var handler = scope.ServiceProvider.GetServices<IDomainEventHandler<TEvent>>().ElementAt(index);
                await handler.HandleAsync((TEvent)domainEvent, cancellationToken);
            }
            catch (Exception ex)
            {
                // During a shutdown any error may be a consequence of it, so it is never counted. Without one, an
                // OperationCanceledException is a timeout inside the handler: a normal failure.
                cancellationToken.ThrowIfCancellationRequested();
                failures.Add(new HandlerFailure(handlers[index], ex));
            }
        }

        return failures;
    }

    /// <summary>One line per failure; each gets an equal share of the length, so a long error never hides another.</summary>
    private static string Describe(List<HandlerFailure> failures)
    {
        var share = (MaxErrorLength / failures.Count) - 1;
        return string.Join('\n', failures.Select(f => Truncate(Storable($"{f.Source}: {f.Exception.GetType().FullName}: {f.Exception.Message}"), share)));
    }

    /// <summary>
    /// PostgreSQL text holds neither NUL nor half a surrogate pair. If saving the failure failed, the attempt would not be
    /// counted and the message would block the queue, so both become U+FFFD (UTF-8 encoding does it for the surrogates).
    /// </summary>
    private static string Storable(string text) => Encoding.UTF8.GetString(Encoding.UTF8.GetBytes(text)).Replace('\0', '\uFFFD');

    private static string Truncate(string text, int length)
    {
        if (text.Length <= length)
        {
            return text;
        }

        // Do not cut a surrogate pair in half: it could not be stored either.
        return text[..(char.IsHighSurrogate(text[length - 1]) ? length - 1 : length)];
    }

    private sealed record HandlerFailure(string Source, Exception Exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Outbox message {MessageId} of type {EventType} failed in {Handler} (attempt {Attempts})")]
    private static partial void LogDispatchFailed(ILogger logger, Exception exception, Guid messageId, string eventType, string handler, int attempts);

    [LoggerMessage(Level = LogLevel.Error, Message = "Outbox message {MessageId} of type {EventType} gave up after {Attempts} attempts; it stays unprocessed for manual review")]
    private static partial void LogGivenUp(ILogger logger, Guid messageId, string eventType, int attempts);
}
