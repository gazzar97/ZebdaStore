using System.Diagnostics;
using Serilog.Context;
using Zebda.Application.Common.Correlation;

namespace Zebda.Api.Http;

/// <summary>
/// Accepts a valid <c>X-Correlation-Id</c> or generates one, returns it on every response and adds it to the
/// Serilog log context and the current <see cref="Activity"/>.
/// </summary>
public sealed class CorrelationIdMiddleware(RequestDelegate next)
{
    public const string ItemKey = "CorrelationId";

    public const string LogProperty = "CorrelationId";

    public async Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var incoming = context.Request.Headers[CorrelationIdRules.HeaderName];
        var correlationId = CorrelationIdRules.Resolve(incoming.Count == 1 ? incoming[0] : null);

        context.Items[ItemKey] = correlationId;
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[CorrelationIdRules.HeaderName] = correlationId;
            return Task.CompletedTask;
        });

        Activity.Current?.SetTag("correlation.id", correlationId);
        Activity.Current?.SetBaggage("correlation.id", correlationId);

        using (LogContext.PushProperty(LogProperty, correlationId))
        {
            await next(context);
        }
    }
}
