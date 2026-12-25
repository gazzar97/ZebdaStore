using System.Security.Cryptography;
using Hangfire;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Npgsql;
using Serilog.Core;
using Testcontainers.PostgreSql;
using Zebda.Api.Endpoints;
using Zebda.Application.Abstractions;
using Zebda.Infrastructure.Identity;
using Zebda.Infrastructure.Persistence;
using Zebda.Infrastructure.Platform;
using Zebda.Infrastructure.Sms;

namespace Zebda.Api.IntegrationTests.Infrastructure;

/// <summary>
/// The API against a real PostgreSQL 17 (Testcontainers). Migrations are applied on startup. Test-only endpoints,
/// event handlers, an in-memory log sink, a fake SMS sender and an adjustable clock are added from here, never in
/// production code. Explicit (non-ephemeral) JWT key and OTP pepper are configured.
/// </summary>
public sealed class ZebdaApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string BootstrapEmail = "bootstrap@zebda.test";
    public const string BootstrapPassword = "Bootstrap-Pass-123";

    private readonly PostgreSqlContainer _database = new PostgreSqlBuilder("postgres:17").Build();

    public static string SigningKeyPem { get; } = CreateSigningKeyPem();

    public static string OtpPepper { get; } = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    /// <summary>
    /// A Production host derived from this factory: the console push provider is refused in Production (P4 Part B
    /// AC 7), so it gets syntactically valid FCM settings (the JSON <c>{}</c> is never parsed: the credential is built on
    /// the first send, and every factory host uses <see cref="FakePushSender"/>).
    /// </summary>
    public static void UseProduction(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.UseEnvironment("Production");
        builder.UseSetting("Notifications:Push:Provider", "Fcm");
        builder.UseSetting("Notifications:Push:Fcm:ProjectId", "zebda-test");
        builder.UseSetting("Notifications:Push:Fcm:ServiceAccountJson", "{}");
    }

    public string ConnectionString => _database.GetConnectionString();

    public InMemoryLogSink Logs { get; } = new();

    public EventRecorder Events { get; } = new();

    public FakeSmsSender Sms { get; } = new();

    public FakePushSender Push { get; } = new();

    public TestClock Clock { get; } = new();

    public TestDeletionBlocker DeletionBlocker { get; } = new();

    public async ValueTask InitializeAsync()
    {
        await _database.StartAsync();

        // Starts the host (applies migrations) and initialises Hangfire storage in schema "hangfire".
        _ = Server;
        _ = Services.GetRequiredService<JobStorage>();
        await SeedAsync();
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _database.DisposeAsync();
    }

    /// <summary>Runs the identity seeder (roles + bootstrap admin) and waits for it.</summary>
    public async Task SeedAsync()
    {
        await using var scope = Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IdentitySeeder>().SeedAsync(CancellationToken.None);
    }

    public ZebdaDbContext CreateDbContext() => CreateDbContext(ConnectionString);

    public static ZebdaDbContext CreateDbContext(string connectionString)
    {
        var builder = new DbContextOptionsBuilder<ZebdaDbContext>();
        ZebdaDbContext.ConfigureNpgsql(builder, connectionString);
        return new ZebdaDbContext(builder.Options);
    }

    /// <summary>Creates an empty database in the same container (for tests that need a pristine schema).</summary>
    public async Task<string> CreateDatabaseAsync(string name)
    {
        await ExecuteAsync($"DROP DATABASE IF EXISTS {name} WITH (FORCE); CREATE DATABASE {name};");
        return new NpgsqlConnectionStringBuilder(ConnectionString) { Database = name }.ConnectionString;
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

    /// <summary>Until that many statements like <paramref name="statement"/> (<c>%</c> = any text) wait for a lock; no other test runs at the same time.</summary>
    public async Task WaitForLockWaitersAsync(int count, string statement)
    {
        for (var attempt = 0; attempt < 200; attempt++)
        {
            var waiting = (await QueryAsync(
                $"SELECT count(*) FROM pg_stat_activity WHERE wait_event_type = 'Lock' AND query LIKE '%{statement}%' AND pid <> pg_backend_pid()", r => r.GetInt64(0))).Single();
            if (waiting >= count)
            {
                return;
            }

            await Task.Delay(50, TestContext.Current.CancellationToken);
        }

        throw new TimeoutException($"{count} statement(s) waiting for a lock were expected.");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:Zebda", ConnectionString);
        builder.UseSetting("Database:MigrateOnStartup", "true");
        builder.UseSetting("Hangfire:ServerEnabled", "false");
        builder.UseSetting("RateLimiting:Default:PermitLimit", "100000");
        builder.UseSetting("RateLimiting:Policies:otp-request:PermitLimit", "100000");
        builder.UseSetting("RateLimiting:Policies:otp-verify:PermitLimit", "100000");
        builder.UseSetting("RateLimiting:Policies:admin-login:PermitLimit", "100000");
        builder.UseSetting("RateLimiting:Policies:images:PermitLimit", "100000");
        builder.UseSetting("RateLimiting:Policies:cart-quote:PermitLimit", "100000");
        builder.UseSetting("RateLimiting:Policies:login-options:PermitLimit", "100000");
        builder.UseSetting("RateLimiting:Policies:password-login:PermitLimit", "100000");
        builder.UseSetting("RateLimiting:Policies:checkout:PermitLimit", "100000");
        builder.UseSetting("RateLimiting:Policies:group-invite-lookup:PermitLimit", "100000");
        builder.UseSetting("RateLimiting:Policies:group-join:PermitLimit", "100000");
        builder.UseSetting("Jwt:SigningKeyPem", SigningKeyPem);
        builder.UseSetting("Identity:Otp:Pepper", OtpPepper);
        builder.UseSetting("Identity:BootstrapAdmin:Email", BootstrapEmail);
        builder.UseSetting("Identity:BootstrapAdmin:FullName", "مدير التجربة");
        builder.UseSetting("Identity:BootstrapAdmin:Password", BootstrapPassword);

        builder.ConfigureTestServices(services =>
        {
            // Tests drive the outbox processor explicitly.
            var poller = services.Single(d => d.ServiceType == typeof(IHostedService) && d.ImplementationType == typeof(OutboxBackgroundService));
            services.Remove(poller);

            // The console SMS provider is replaced by a recorder, so its Production guard does not apply here.
            services.RemoveAll<IValidateOptions<SmsOptions>>();
            services.RemoveAll<ISmsSender>();
            services.AddSingleton<ISmsSender>(Sms);

            // No test reaches Google: every host (incl. the Production and FCM-configured ones) gets the fake sender.
            services.RemoveAll<Zebda.Application.Notifications.Abstractions.IPushSender>();
            services.AddSingleton<Zebda.Application.Notifications.Abstractions.IPushSender>(Push);
            services.AddSingleton<TimeProvider>(Clock);
            services.AddSingleton<Zebda.Application.Identity.Contracts.IAccountDeletionBlocker>(DeletionBlocker);
            services.AddSingleton<IStartupFilter, TestClientIpStartupFilter>();

            services.AddSingleton<ILogEventSink>(Logs);
            services.AddSingleton(Events);
            services.AddSingleton<IdempotencyCounter>();
            services.AddSingleton<IApiEndpointsContributor, TestEndpoints>();
            services.AddScoped<IDomainEventHandler<RecordedEvent>, RecordingHandler>();
            services.AddScoped<IDomainEventHandler<FailingEvent>, FailingHandler>();
            services.AddScoped<FluentValidation.IValidator<TestCreateRequest>, TestCreateRequestValidator>();
        });
    }

    private static string CreateSigningKeyPem()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        return key.ExportPkcs8PrivateKeyPem();
    }
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ZebdaApiFactory>
{
    public const string Name = "api";
}
