using Microsoft.Extensions.Options;
using Zebda.ApiClient;

namespace Zebda.Admin.Components.Shared;

/// <summary>Turns the API's relative image URLs into browser-reachable ones (<c>ApiClient:PublicBaseUrl</c>, docs/09 A03).</summary>
public sealed class ApiImageUrls(IOptions<ApiClientOptions> options)
{
    public string? Resolve(string? relative) => options.Value.ImageUrl(relative);
}
