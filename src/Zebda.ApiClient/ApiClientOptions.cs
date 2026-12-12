using System.ComponentModel.DataAnnotations;

namespace Zebda.ApiClient;

/// <summary>Settings for the generated API client (section <c>ApiClient</c>).</summary>
public sealed class ApiClientOptions
{
    public const string SectionName = "ApiClient";

    /// <summary>Base URL of Zebda.Api, e.g. <c>http://api:8080</c>.</summary>
    [Required(ErrorMessage = "ApiClient:BaseUrl is required.")]
    [Url]
    public string BaseUrl { get; set; } = string.Empty;

    /// <summary>
    /// Browser-reachable API origin for <c>&lt;img src&gt;</c> (e.g. <c>http://localhost:5080</c>); empty → <see cref="BaseUrl"/>.
    /// </summary>
    [Url]
    public string? PublicBaseUrl { get; set; }

    [Range(1, 300)]
    public int TimeoutSeconds { get; set; } = 10;

    /// <summary>
    /// Resolves a relative API URL (e.g. <c>/api/v1/images/{id}/thumb</c>) against <see cref="PublicBaseUrl"/>
    /// (or <see cref="BaseUrl"/>); absolute http(s) URLs and empty values are returned unchanged, other absolute URIs
    /// (e.g. <c>file:</c>) give <c>null</c>. Platform-independent: on Linux/macOS <c>Uri.TryCreate("/x", UriKind.Absolute)</c>
    /// succeeds as <c>file:///x</c>, so only an http(s) scheme counts as "already absolute".
    /// </summary>
    public string? ImageUrl(string? relative)
    {
        if (string.IsNullOrWhiteSpace(relative))
        {
            return relative;
        }

        if (relative.StartsWith("//", StringComparison.Ordinal))
        {
            // Protocol-relative: another host, never an API image path.
            return null;
        }

        if (!relative.StartsWith('/') && Uri.TryCreate(relative, UriKind.Absolute, out var absolute))
        {
            return IsHttp(absolute) ? relative : null;
        }

        var origin = string.IsNullOrWhiteSpace(PublicBaseUrl) ? BaseUrl : PublicBaseUrl;
        if (!Uri.TryCreate(origin, UriKind.Absolute, out var baseUri) || !IsHttp(baseUri))
        {
            return relative;
        }

        return new Uri(baseUri, relative).ToString();
    }

    private static bool IsHttp(Uri uri) => uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps;
}
