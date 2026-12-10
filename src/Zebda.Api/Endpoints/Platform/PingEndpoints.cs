namespace Zebda.Api.Endpoints.Platform;

/// <summary>Anonymous connectivity check (docs/06 §4); no database access.</summary>
public static class PingEndpoints
{
    public static IEndpointRouteBuilder MapPingEndpoints(this IEndpointRouteBuilder api)
    {
        api.MapGet("/ping", (TimeProvider timeProvider) =>
                TypedResults.Ok(new PingResponse("ok", timeProvider.GetUtcNow().UtcDateTime)))
            .WithName("Ping")
            .WithTags("Platform")
            .WithSummary("فحص الاتصال بالخادم")
            .AllowAnonymous();

        return api;
    }
}

/// <param name="Status">Always <c>ok</c>.</param>
/// <param name="ServerTime">Current server time (UTC, ISO-8601).</param>
public sealed record PingResponse(string Status, DateTime ServerTime);
