using System.Globalization;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace Zebda.Api.Http.RateLimiting;

/// <summary>
/// Global fixed-window limiter per user (or client IP) plus per-IP and per-customer named policies (docs/06 §5);
/// <c>/health/*</c> and the image endpoint (own <c>images</c> policy; image widgets send no token, carrier NAT) skip the global limiter.
/// </summary>
public static class RateLimitingSetup
{
    public static IServiceCollection AddZebdaRateLimiting(this IServiceCollection services)
    {
        services.AddOptions<RateLimitingOptions>()
            .BindConfiguration(RateLimitingOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        foreach (var (name, (permitLimit, windowSeconds)) in RateLimitPolicies.PerIpDefaults.Concat(RateLimitPolicies.PerUserDefaults))
        {
            services.AddOptions<RateLimitPolicyOptions>(name)
                .Configure(options =>
                {
                    options.PermitLimit = permitLimit;
                    options.WindowSeconds = windowSeconds;
                })
                .BindConfiguration(RateLimitPolicyOptions.SectionPrefix + name)
                .ValidateDataAnnotations()
                .ValidateOnStart();
        }

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
            {
                if (context.Request.Path.StartsWithSegments("/health", StringComparison.OrdinalIgnoreCase))
                {
                    return RateLimitPartition.GetNoLimiter("health");
                }

                // Only the matched image endpoint (its own per-IP "images" policy) skips the global limiter; unmatched paths
                // under /api/v1/images stay limited.
                if (context.GetEndpoint()?.Metadata.GetMetadata<EnableRateLimitingAttribute>()?.PolicyName == RateLimitPolicies.Images)
                {
                    return RateLimitPartition.GetNoLimiter("images");
                }

                var settings = context.RequestServices.GetRequiredService<IOptions<RateLimitingOptions>>().Value;
                return RateLimitPartition.GetFixedWindowLimiter(PartitionKey(context), _ => FixedWindow(settings.PermitLimit, settings.WindowSeconds));
            });

            foreach (var name in RateLimitPolicies.PerIpDefaults.Keys)
            {
                options.AddPolicy(name, context =>
                {
                    var settings = context.RequestServices.GetRequiredService<IOptionsMonitor<RateLimitPolicyOptions>>().Get(name);
                    return RateLimitPartition.GetFixedWindowLimiter($"{name}:{ClientIp(context)}", _ => FixedWindow(settings.PermitLimit, settings.WindowSeconds));
                });
            }

            foreach (var name in RateLimitPolicies.PerUserDefaults.Keys)
            {
                options.AddPolicy(name, context =>
                {
                    var settings = context.RequestServices.GetRequiredService<IOptionsMonitor<RateLimitPolicyOptions>>().Get(name);
                    return RateLimitPartition.GetFixedWindowLimiter($"{name}:{PartitionKey(context)}", _ => FixedWindow(settings.PermitLimit, settings.WindowSeconds));
                });
            }

            options.OnRejected = OnRejectedAsync;
        });

        return services;
    }

    internal static string PartitionKey(HttpContext context)
    {
        var userId = context.User.Identity?.IsAuthenticated == true
            ? context.User.FindFirstValue("sub") ?? context.User.FindFirstValue(ClaimTypes.NameIdentifier)
            : null;

        return userId is not null ? $"user:{userId}" : $"ip:{ClientIp(context)}";
    }

    internal static string ClientIp(HttpContext context) => context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    private static FixedWindowRateLimiterOptions FixedWindow(int permitLimit, int windowSeconds) => new()
    {
        PermitLimit = permitLimit,
        Window = TimeSpan.FromSeconds(windowSeconds),
        QueueLimit = 0,
        AutoReplenishment = true,
    };

    private static async ValueTask OnRejectedAsync(OnRejectedContext context, CancellationToken cancellationToken)
    {
        var http = context.HttpContext;
        var retryAfterSeconds = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter)
            ? (int)Math.Ceiling(retryAfter.TotalSeconds)
            : http.RequestServices.GetRequiredService<IOptions<RateLimitingOptions>>().Value.WindowSeconds;

        http.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        http.Response.Headers.RetryAfter = Math.Max(1, retryAfterSeconds).ToString(CultureInfo.InvariantCulture);

        await CommonErrors.RateLimited.ToProblem().ExecuteAsync(http);
    }
}
