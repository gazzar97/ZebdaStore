using Hangfire;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using Serilog.Core;
using Testcontainers.PostgreSql;
using Zebda.Api.Endpoints;
using Zebda.Application.Abstractions;
using Zebda.Infrastructure.Persistence;
using Zebda.Infrastructure.Platform;

namespace Zebda.Api.IntegrationTests.Infrastructure;

/// <summary>
/// The API against a real PostgreSQL 17 (Testcontainers). Migrations are applied on startup. Test-only endpoints,
/// event handlers and an in-memory log sink are added from here, never in production code.
/// </summary>
public sealed class ZebdaApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _database = new PostgreSqlBuilder("postgres:17").Build();

    public string ConnectionString => _database.GetConnectionString();

    public InMemoryLogSink Logs { get; } = new();

    public EventRecorder Events { get; } = new();

    public async ValueTask InitializeAsync()
    {
        await _database.StartAsync();

        // Starts the host (applies migrations) and initialises Hangfire storage in schema "hangfire".
        _ = Server;
        _ = Services.GetRequiredService<JobStorage>();
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _database.DisposeAsync();
    }

    public ZebdaDbContext CreateDbContext()
    {
        var builder = new DbContextOptionsBuilder<ZebdaDbContext>();
        ZebdaDbContext.ConfigureNpgsql(builder, ConnectionString);
        return new ZebdaDbContext(builder.Options);
    }

    public async Task<List<T>> QueryAsync<T>(string sql, Func<NpgsqlDataReader, T> map)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync();

        var rows = new List<T>();
        while (await reader.ReadAsync())
        {
            rows.Add(map(reader));
        }

        return rows;
    }

    public async Task ExecuteAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:Zebda", ConnectionString);
        builder.UseSetting("Database:MigrateOnStartup", "true");
        builder.UseSetting("Hangfire:ServerEnabled", "false");
        builder.UseSetting("RateLimiting:Default:PermitLimit", "100000");

        builder.ConfigureTestServices(services =>
        {
            // Tests drive the outbox processor explicitly.
            var poller = services.Single(d => d.ServiceType == typeof(IHostedService) && d.ImplementationType == typeof(OutboxBackgroundService));
            services.Remove(poller);

            services.AddSingleton<ILogEventSink>(Logs);
            services.AddSingleton(Events);
            services.AddSingleton<IdempotencyCounter>();
            services.AddSingleton<IApiEndpointsContributor, TestEndpoints>();
            services.AddScoped<IDomainEventHandler<RecordedEvent>, RecordingHandler>();
            services.AddScoped<IDomainEventHandler<FailingEvent>, FailingHandler>();
            services.AddScoped<FluentValidation.IValidator<TestCreateRequest>, TestCreateRequestValidator>();
        });
    }
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ZebdaApiFactory>
{
    public const string Name = "api";
}
