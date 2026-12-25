using Hangfire;
using Hangfire.PostgreSql;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Zebda.Application.Abstractions;
using Zebda.Application.Cart;
using Zebda.Application.Platform.Settings;
using Zebda.Infrastructure.Cart.Persistence;
using Zebda.Infrastructure.Catalog;
using Zebda.Infrastructure.Gamification;
using Zebda.Infrastructure.Identity;
using Zebda.Infrastructure.Jobs;
using Zebda.Infrastructure.Notifications;
using Zebda.Infrastructure.Ordering;
using Zebda.Infrastructure.Persistence;
using Zebda.Infrastructure.Platform;
using Zebda.Infrastructure.Platform.Settings;
using Zebda.Infrastructure.Pricing;
using Zebda.Infrastructure.Rewards;

namespace Zebda.Infrastructure;

public static class DependencyInjection
{
    /// <summary>
    /// Registers persistence, outbox, idempotency, audit, identity (P1) and Hangfire.
    /// </summary>
    /// <param name="runtimeServices">
    /// <c>false</c> during build-time OpenAPI generation: no connection-string validation, no hosted services
    /// and no Hangfire server, so the app can start without a database.
    /// </param>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration, bool runtimeServices = true)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var database = services.AddOptions<DatabaseOptions>()
            .Configure<IConfiguration>((options, config) =>
            {
                config.GetSection(DatabaseOptions.SectionName).Bind(options);
                options.ConnectionString = config.GetConnectionString(DatabaseOptions.ConnectionStringName) ?? string.Empty;
            });
        var outbox = services.AddOptions<OutboxOptions>().BindConfiguration(OutboxOptions.SectionName);
        var idempotency = services.AddOptions<IdempotencyOptions>().BindConfiguration(IdempotencyOptions.SectionName);
        services.AddOptions<HangfireOptions>().BindConfiguration(HangfireOptions.SectionName);

        if (runtimeServices)
        {
            database.ValidateDataAnnotations().ValidateOnStart();
            outbox.ValidateDataAnnotations().ValidateOnStart();
            idempotency.ValidateDataAnnotations().ValidateOnStart();
        }

        services.AddScoped<AuditSaveChangesInterceptor>();
        services.AddDbContext<ZebdaDbContext>((sp, options) =>
        {
            ZebdaDbContext.ConfigureNpgsql(options, sp.GetRequiredService<IOptions<DatabaseOptions>>().Value.ConnectionString);
            options.AddInterceptors(sp.GetRequiredService<AuditSaveChangesInterceptor>());
        });

        services.AddScoped<IOutbox, Outbox>();
        services.AddScoped<IIdempotencyStore, IdempotencyStore>();
        services.AddScoped<IAuditTrail, AuditTrail>();
        services.AddScoped<OutboxProcessor>();
        services.AddSingleton<DomainEventTypeRegistry>();
        services.AddScoped<PurgeIdempotencyKeysJob>();
        services.AddScoped<PurgeOutboxMessagesJob>();
        services.AddScoped<ReportFailedOutboxJob>();
        services.AddIdentityInfrastructure(runtimeServices);
        services.AddCatalogInfrastructure(configuration, runtimeServices);
        services.AddPricingInfrastructure();
        services.AddScoped<ICartRepository, CartRepository>();
        services.AddScoped<ISettingsStore, SettingsStore>();

        services.AddOrderingInfrastructure();
        services.AddNotificationsInfrastructure(runtimeServices);
        services.AddRewardsInfrastructure();
        services.AddGamificationInfrastructure(runtimeServices);

        services.AddHangfire((sp, config) => config
            .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
            .UseSimpleAssemblyNameTypeSerializer()
            .UseRecommendedSerializerSettings()
            .UsePostgreSqlStorage(
                bootstrapper => bootstrapper.UseNpgsqlConnection(sp.GetRequiredService<IOptions<DatabaseOptions>>().Value.ConnectionString),
                new PostgreSqlStorageOptions { SchemaName = Schemas.Hangfire, PrepareSchemaIfNecessary = true }));

        if (runtimeServices)
        {
            services.AddHostedService<OutboxBackgroundService>();
            services.AddHostedService<RecurringJobsRegistrar>();

            if (configuration.GetSection(HangfireOptions.SectionName).Get<HangfireOptions>()?.ServerEnabled ?? true)
            {
                // Not AddHangfireServer(): that resolves the storage (a DB connection) during host start.
                services.AddHostedService<HangfireServerHost>();
            }
        }

        return services;
    }

    /// <summary>Applies pending migrations when <c>Database:MigrateOnStartup</c> is <c>true</c>.</summary>
    public static async Task MigrateDatabaseIfConfiguredAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(services);

        if (!services.GetRequiredService<IOptions<DatabaseOptions>>().Value.MigrateOnStartup)
        {
            return;
        }

        await using var scope = services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ZebdaDbContext>();
        await dbContext.Database.MigrateAsync(cancellationToken);
    }
}
