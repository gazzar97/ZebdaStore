using System.Collections.Concurrent;
using System.Data.Common;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Zebda.Application.Abstractions;
using Zebda.Domain.Common;
using Zebda.Infrastructure.Persistence;
using Zebda.Infrastructure.Platform;

namespace Zebda.Api.IntegrationTests.Infrastructure;

public sealed record ProbeEvent(Guid Marker) : IDomainEvent;

/// <summary>What the two handlers of <see cref="ProbeEvent"/> do in the current test, and the calls they received.</summary>
public sealed class ProbeScript
{
    public Func<ZebdaDbContext, ProbeEvent, CancellationToken, Task> First { get; set; } = (_, _, _) => Task.CompletedTask;

    public Func<ZebdaDbContext, ProbeEvent, CancellationToken, Task> Second { get; set; } = (_, _, _) => Task.CompletedTask;

    public ConcurrentQueue<(string Handler, Guid Marker)> Calls { get; } = new();

    public int CallsOf(string handler, Guid marker) => Calls.Count(c => c == (handler, marker));
}

public sealed class FirstProbeHandler(ZebdaDbContext dbContext, ProbeScript script) : IDomainEventHandler<ProbeEvent>
{
    public Task HandleAsync(ProbeEvent domainEvent, CancellationToken cancellationToken)
    {
        script.Calls.Enqueue(("First", domainEvent.Marker));
        return script.First(dbContext, domainEvent, cancellationToken);
    }
}

public sealed class SecondProbeHandler(ZebdaDbContext dbContext, ProbeScript script) : IDomainEventHandler<ProbeEvent>
{
    public Task HandleAsync(ProbeEvent domainEvent, CancellationToken cancellationToken)
    {
        script.Calls.Enqueue(("Second", domainEvent.Marker));
        return script.Second(dbContext, domainEvent, cancellationToken);
    }
}

/// <summary>
/// The real outbox processor with two scripted handlers, its own frozen clock and captured logs, on the given database.
/// A handler's "effect" is an already processed outbox row of type <c>effect:&lt;name&gt;:&lt;marker&gt;</c>.
/// </summary>
public sealed class OutboxHarness : IAsyncDisposable
{
    private readonly ServiceProvider _services;
    private readonly string _connectionString;
    private readonly DateTimeOffset _start = new(2027, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private int _enqueued;

    public OutboxHarness(string connectionString, int batchSize = 50)
    {
        _connectionString = connectionString;
        Clock.Freeze(_start);

        var services = new ServiceCollection();
        services.AddLogging(b => b.AddProvider(Logs).SetMinimumLevel(LogLevel.Warning));
        services.AddDbContext<ZebdaDbContext>(o =>
        {
            ZebdaDbContext.ConfigureNpgsql(o, connectionString);
            o.AddInterceptors(PollFaults);
        });
        services.Configure<OutboxOptions>(o => (o.BatchSize, o.PollIntervalSeconds) = (batchSize, 1));
        services.AddSingleton<TimeProvider>(Clock);
        services.AddSingleton<DomainEventTypeRegistry>();
        services.AddSingleton(Script);
        services.AddScoped<OutboxProcessor>();
        services.AddScoped<IDomainEventHandler<ProbeEvent>, FirstProbeHandler>();
        services.AddScoped<IDomainEventHandler<ProbeEvent>, SecondProbeHandler>();
        services.AddHostedService<OutboxBackgroundService>();
        _services = services.BuildServiceProvider();
    }

    public TestClock Clock { get; } = new();

    public ProbeScript Script { get; } = new();

    public LogCapture Logs { get; } = new();

    /// <summary>Errors for the next polls, thrown before the processor claims a row.</summary>
    public TransactionFaults PollFaults { get; } = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>On the shared test database. Unprocessed rows of earlier tests are removed: the processor would claim them.</summary>
    public static async Task<OutboxHarness> CreateAsync(ZebdaApiFactory factory, int batchSize = 50)
    {
        ArgumentNullException.ThrowIfNull(factory);
        await factory.ExecuteAsync("DELETE FROM platform.outbox_messages WHERE processed_at IS NULL");
        return new OutboxHarness(factory.ConnectionString, batchSize);
    }

    public BackgroundService CreateBackgroundService() => (BackgroundService)_services.GetRequiredService<IHostedService>();

    /// <summary>Adds an unprocessed event, each a millisecond after the one before. Its marker is also the row id.</summary>
    public async Task<Guid> EnqueueAsync()
    {
        var marker = Guid.CreateVersion7();
        await using var db = ZebdaApiFactory.CreateDbContext(_connectionString);
        db.OutboxMessages.Add(new OutboxMessage
        {
            Id = marker,
            Type = typeof(ProbeEvent).FullName!,
            Payload = JsonSerializer.Serialize(new ProbeEvent(marker), JsonSerializerOptions.Web),
            OccurredAt = _start.AddMilliseconds(_enqueued++),
        });
        await db.SaveChangesAsync(Ct);
        return marker;
    }

    public async Task<int> ProcessAsync(CancellationToken? cancellationToken = null)
    {
        await using var scope = _services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<OutboxProcessor>().ProcessBatchAsync(cancellationToken ?? Ct);
    }

    public async Task<OutboxMessage> LoadAsync(Guid id)
    {
        await using var db = ZebdaApiFactory.CreateDbContext(_connectionString);
        return await db.OutboxMessages.AsNoTracking().SingleAsync(m => m.Id == id, Ct);
    }

    public static void AddEffect(ZebdaDbContext dbContext, string name, Guid marker)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        dbContext.OutboxMessages.Add(new OutboxMessage
        {
            Id = Guid.CreateVersion7(),
            Type = EffectType(name, marker),
            Payload = "{}",
            OccurredAt = DateTimeOffset.UtcNow,
            ProcessedAt = DateTimeOffset.UtcNow,
        });
    }

    public async Task<int> CountEffectsAsync(string name, Guid marker)
    {
        var type = EffectType(name, marker);
        await using var db = ZebdaApiFactory.CreateDbContext(_connectionString);
        return await db.OutboxMessages.CountAsync(m => m.Type == type, Ct);
    }

    public ValueTask DisposeAsync() => _services.DisposeAsync();

    private static string EffectType(string name, Guid marker) => $"effect:{name}:{marker}";
}

/// <summary>Throws the queued errors, one for each transaction that is about to start.</summary>
public sealed class TransactionFaults : DbTransactionInterceptor
{
    private readonly ConcurrentQueue<Exception> _errors = new();

    public void Enqueue(Exception error) => _errors.Enqueue(error);

    public override ValueTask<InterceptionResult<DbTransaction>> TransactionStartingAsync(
        DbConnection connection, TransactionStartingEventData eventData, InterceptionResult<DbTransaction> result, CancellationToken cancellationToken = default) =>
        _errors.TryDequeue(out var error) ? throw error : ValueTask.FromResult(result);
}

public sealed class LogCapture : ILoggerProvider, ILogger
{
    public ConcurrentQueue<(LogLevel Level, string Message)> Entries { get; } = new();

    public IEnumerable<string> At(LogLevel level) => Entries.Where(e => e.Level == level).Select(e => e.Message);

    public ILogger CreateLogger(string categoryName) => this;

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        ArgumentNullException.ThrowIfNull(formatter);
        Entries.Enqueue((logLevel, formatter(state, exception)));
    }

    public void Dispose()
    {
        // Nothing to release.
    }
}
