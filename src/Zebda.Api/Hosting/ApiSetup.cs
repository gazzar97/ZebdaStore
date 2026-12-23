using System.Globalization;
using System.Text.Json.Serialization;
using FluentValidation;
using Serilog;
using Zebda.Api.Endpoints;
using Zebda.Api.Http;
using Zebda.Api.Http.Auth;
using Zebda.Api.Http.Idempotency;
using Zebda.Api.Http.Json;
using Zebda.Api.Http.OpenApi;
using Zebda.Api.Http.RateLimiting;
using Zebda.Application;
using Zebda.Application.Abstractions;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Api.Hosting;

/// <summary>Composition root for the HTTP layer.</summary>
public static class ApiSetup
{
    public static IServiceCollection AddZebdaApi(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentActor, HttpCurrentActor>();

        // Use cases: plain handlers registered by assembly scanning (no mediator).
        services.Scan(scan => scan
            .FromAssemblies(Application.AssemblyReference.Assembly, typeof(Infrastructure.DependencyInjection).Assembly)
            .AddClasses(
                classes => classes.AssignableToAny(typeof(ICommandHandler<,>), typeof(IQueryHandler<,>), typeof(IDomainEventHandler<>)),
                publicOnly: false)
            .AsImplementedInterfaces()
            .WithScopedLifetime());
        services.AddApplication();

        ValidatorOptions.Global.LanguageManager.Culture = CultureInfo.GetCultureInfo("ar");
        services.AddValidatorsFromAssembly(Application.AssemblyReference.Assembly, includeInternalTypes: true);

        services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false);
        services.ConfigureHttpJsonOptions(options =>
        {
            options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
            options.SerializerOptions.Converters.Add(new OffsetDateTimeConverter());
            options.SerializerOptions.NumberHandling = JsonNumberHandling.Strict;
        });
        services.AddZebdaProblemDetails();
        services.AddZebdaAuth();
        services.AddZebdaRateLimiting();
        services.AddZebdaOpenApi();

        services.AddHealthChecks()
            .AddDbContextCheck<ZebdaDbContext>("database", tags: [EndpointMappings.ReadyTag]);

        return services;
    }

    public static WebApplication UseZebdaPipeline(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        app.UseMiddleware<CorrelationIdMiddleware>();
        app.UseSerilogRequestLogging(options =>
        {
            // Use this host's logger rather than the static Log.Logger (shared by every host in the process).
            options.Logger = app.Services.GetRequiredService<Serilog.ILogger>();
            options.EnrichDiagnosticContext = (diagnostics, http) =>
            {
                if (http.Items.TryGetValue(CorrelationIdMiddleware.ItemKey, out var id))
                {
                    diagnostics.Set(CorrelationIdMiddleware.LogProperty, id);
                }
            };
        });
        app.UseExceptionHandler();
        app.UseStatusCodePages();
        app.UseRouting();

        // Before the rate limiter so per-user partitions see the authenticated "sub".
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseRateLimiter();
        app.UseMiddleware<IdempotencyBufferingMiddleware>();

        return app;
    }
}
