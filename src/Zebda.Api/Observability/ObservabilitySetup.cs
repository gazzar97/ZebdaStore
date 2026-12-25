using Npgsql;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Serilog;
using Serilog.Formatting.Compact;

namespace Zebda.Api.Observability;

/// <summary>Serilog (compact JSON to stdout) and OpenTelemetry (traces + metrics; OTLP only when configured).</summary>
public static class ObservabilitySetup
{
    public const string OtlpEndpointVariable = "OTEL_EXPORTER_OTLP_ENDPOINT";

    private const string UrlPathTag = "url.path";

    public static WebApplicationBuilder AddZebdaObservability(this WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        // Sinks registered in DI as ILogEventSink (e.g. by tests) are picked up by ReadFrom.Services. preserveStaticLogger keeps each
        // host on its own logger: with the static Log.Logger, disposing one host (tests create several) silenced the others.
        builder.Services.AddSerilog((services, logger) => logger
            .ReadFrom.Configuration(builder.Configuration)
            .ReadFrom.Services(services)
            .Enrich.FromLogContext()
            .Enrich.With<InviteCodeEnricher>()
            .WriteTo.Console(new RenderedCompactJsonFormatter()),
            preserveStaticLogger: true);

        var telemetry = builder.Services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService("zebda-api"))
            .WithTracing(tracing => tracing
                .AddAspNetCoreInstrumentation(options =>
                {
                    options.Filter = context => !context.Request.Path.StartsWithSegments("/health", StringComparison.OrdinalIgnoreCase);
                    options.EnrichWithHttpRequest = (span, _) =>
                    {
                        if (span.GetTagItem(UrlPathTag) is string path)
                        {
                            span.SetTag(UrlPathTag, InviteCodePath.Redact(path));
                        }
                    };
                })
                .AddHttpClientInstrumentation()
                .AddNpgsql())
            .WithMetrics(metrics => metrics
                .AddAspNetCoreInstrumentation()
                .AddHttpClientInstrumentation()
                .AddNpgsqlInstrumentation());

        if (!string.IsNullOrWhiteSpace(builder.Configuration[OtlpEndpointVariable]))
        {
            telemetry.UseOtlpExporter();
        }

        return builder;
    }
}
