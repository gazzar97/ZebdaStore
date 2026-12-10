using System.Collections.Concurrent;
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
/// Claims a batch of unprocessed outbox rows (<c>FOR UPDATE SKIP LOCKED</c>, multi-instance safe), dispatches each
/// event to all <see cref="IDomainEventHandler{TEvent}"/> registrations and records the outcome.
/// </summary>
public sealed partial class OutboxProcessor(
    ZebdaDbContext dbContext,
    IServiceScopeFactory scopeFactory,
    DomainEventTypeRegistry typeRegistry,
    IOptions<OutboxOptions> options,
    TimeProvider timeProvider,
    ILogger<OutboxProcessor> logger)
{
    private const int MaxErrorLength = 2000;

    private static readonly ConcurrentDictionary<Type, Func<IServiceProvider, IDomainEvent, CancellationToken, Task>> Dispatchers = new();

    /// <summary>Processes one batch and returns the number of rows claimed.</summary>
    public async Task<int> ProcessBatchAsync(CancellationToken cancellationToken)
    {
        var settings = options.Value;

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        var messages = await dbContext.OutboxMessages
            .FromSql($"""
                SELECT * FROM platform.outbox_messages
                WHERE processed_at IS NULL AND attempts < {settings.MaxAttempts}
                ORDER BY occurred_at
                LIMIT {settings.BatchSize}
                FOR UPDATE SKIP LOCKED
                """)
            .ToListAsync(cancellationToken);

        foreach (var message in messages)
        {
            try
            {
                await DispatchAsync(message, cancellationToken);
                message.ProcessedAt = timeProvider.GetUtcNow();
                message.LastError = null;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                message.Attempts++;
                var error = $"{ex.GetType().FullName}: {ex.Message}";
                message.LastError = error.Length > MaxErrorLength ? error[..MaxErrorLength] : error;
                LogDispatchFailed(logger, ex, message.Id, message.Type, message.Attempts);
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return messages.Count;
    }

    private async Task DispatchAsync(OutboxMessage message, CancellationToken cancellationToken)
    {
        var eventType = typeRegistry.Resolve(message.Type)
            ?? throw new InvalidOperationException($"Unknown domain event type '{message.Type}'.");

        var domainEvent = JsonSerializer.Deserialize(message.Payload, eventType, OutboxJson.Options) as IDomainEvent
            ?? throw new InvalidOperationException($"Outbox message {message.Id} has an empty payload.");

        var dispatch = Dispatchers.GetOrAdd(eventType, CreateDispatcher);

        await using var scope = scopeFactory.CreateAsyncScope();
        await dispatch(scope.ServiceProvider, domainEvent, cancellationToken);
    }

    private static Func<IServiceProvider, IDomainEvent, CancellationToken, Task> CreateDispatcher(Type eventType)
    {
        var method = typeof(OutboxProcessor)
            .GetMethod(nameof(DispatchToHandlersAsync), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!
            .MakeGenericMethod(eventType);

        return method.CreateDelegate<Func<IServiceProvider, IDomainEvent, CancellationToken, Task>>();
    }

    private static async Task DispatchToHandlersAsync<TEvent>(IServiceProvider services, IDomainEvent domainEvent, CancellationToken cancellationToken)
        where TEvent : IDomainEvent
    {
        foreach (var handler in services.GetServices<IDomainEventHandler<TEvent>>())
        {
            await handler.HandleAsync((TEvent)domainEvent, cancellationToken);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Outbox message {MessageId} of type {EventType} failed (attempt {Attempts})")]
    private static partial void LogDispatchFailed(ILogger logger, Exception exception, Guid messageId, string eventType, int attempts);
}
