using System.Globalization;
using Zebda.ApiClient;

namespace Zebda.Admin.Components.Shared;

/// <summary>Africa/Cairo display and filter conversions (times are UTC on the wire, docs/09 A14/A15).</summary>
public static class AdminFormat
{
    private static readonly (TimeZoneInfo Zone, bool Found) Resolved = ResolveCairo(TryFindSystemZone);

    public static TimeZoneInfo Cairo => Resolved.Zone;

    /// <summary>False when the host has no tz data for Cairo and a fixed UTC+2 zone (no DST) is used instead.</summary>
    public static bool CairoTimeZoneFound => Resolved.Found;

    public static string CairoDateTime(DateTimeOffset? value) =>
        value is { } v ? TimeZoneInfo.ConvertTime(v, Cairo).ToString("yyyy/MM/dd HH:mm", CultureInfo.InvariantCulture) : "—";

    /// <summary>Start of the given Cairo calendar day as a UTC instant.</summary>
    public static DateTimeOffset CairoDayStartUtc(DateOnly day)
    {
        var local = day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(local, Cairo), TimeSpan.Zero);
    }

    /// <summary>[from, to) UTC bounds for an inclusive range of Cairo days.</summary>
    public static (DateTimeOffset? From, DateTimeOffset? To) CairoRangeUtc(DateOnly? from, DateOnly? to) =>
        (from is { } f ? CairoDayStartUtc(f) : null, to is { } t ? CairoDayStartUtc(t.AddDays(1)) : null);

    public static string ETagOf(SwaggerResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);

        return response.Headers.FirstOrDefault(h => string.Equals(h.Key, "ETag", StringComparison.OrdinalIgnoreCase)).Value?.FirstOrDefault()
            ?? string.Empty;
    }

    /// <summary>Local paths only ("/x"), never "//host" or absolute URLs; otherwise "/".</summary>
    public static string SafeReturnUrl(string? returnUrl) =>
        !string.IsNullOrEmpty(returnUrl)
        && returnUrl[0] == '/'
        && (returnUrl.Length == 1 || (returnUrl[1] != '/' && returnUrl[1] != '\\'))
        && !returnUrl.StartsWith("/login", StringComparison.OrdinalIgnoreCase)
            ? returnUrl
            : "/";

    /// <summary>Africa/Cairo (IANA) or Egypt Standard Time (Windows); otherwise a fixed UTC+2 fallback flagged as not found.</summary>
    public static (TimeZoneInfo Zone, bool Found) ResolveCairo(Func<string, TimeZoneInfo?> find)
    {
        ArgumentNullException.ThrowIfNull(find);

        var zone = find("Africa/Cairo") ?? find("Egypt Standard Time");
        return zone is not null
            ? (zone, true)
            : (TimeZoneInfo.CreateCustomTimeZone("Africa/Cairo", TimeSpan.FromHours(2), "Africa/Cairo", "Africa/Cairo"), false);
    }

    private static TimeZoneInfo? TryFindSystemZone(string id) => TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zone) ? zone : null;
}
