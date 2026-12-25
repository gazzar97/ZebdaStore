using System.Text.RegularExpressions;
using Serilog.Core;
using Serilog.Events;

namespace Zebda.Api.Observability;

/// <summary>
/// An invite code is a key to a group, so it must not stand in logs and traces (P5 B3d). By path and not by endpoint, because a wrong
/// method and an unknown path below the code have no endpoint and are logged too.
/// </summary>
internal static partial class InviteCodePath
{
    /// <summary><c>/api/v1/group-orders/invite/K7M3QX9P/join</c> becomes <c>/api/v1/group-orders/invite/{code}/join</c>; any other path stays.</summary>
    public static string Redact(string path) => Code().Replace(path, "{code}");

    [GeneratedRegex("(?<=/group-orders/+invite/+)[^/]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Code();
}

/// <summary>
/// ASP.NET Core adds <c>RequestPath</c> to every line that is written during a request, not only to the request log. With a lower log
/// level it also writes <c>Path</c> and others, so every text is checked and not one name.
/// </summary>
internal sealed class InviteCodeEnricher : ILogEventEnricher
{
    public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
    {
        List<LogEventProperty>? redacted = null;
        foreach (var (name, value) in logEvent.Properties)
        {
            if (value is ScalarValue { Value: string text } && InviteCodePath.Redact(text) is var safe && safe != text)
            {
                (redacted ??= []).Add(new LogEventProperty(name, new ScalarValue(safe)));
            }
        }

        foreach (var property in redacted ?? [])
        {
            logEvent.AddOrUpdateProperty(property);
        }
    }
}
