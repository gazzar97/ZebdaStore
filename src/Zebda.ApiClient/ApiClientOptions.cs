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

    [Range(1, 300)]
    public int TimeoutSeconds { get; set; } = 10;
}
