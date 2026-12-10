using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Zebda.ApiClient;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="IZebdaApiClient"/> over <see cref="IHttpClientFactory"/>; <c>ApiClient:BaseUrl</c> is
    /// validated on start. Returns the client builder so hosts can add handlers (e.g. the Admin bearer handler).
    /// </summary>
    public static IHttpClientBuilder AddZebdaApiClient(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<ApiClientOptions>()
            .Bind(configuration.GetSection(ApiClientOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        return services.AddHttpClient<IZebdaApiClient, ZebdaApiClient>(ConfigureHttpClient);
    }

    /// <summary>Applies <c>ApiClient:BaseUrl</c> and the timeout to an API <see cref="HttpClient"/>.</summary>
    public static void ConfigureHttpClient(IServiceProvider services, HttpClient http)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(http);

        var options = services.GetRequiredService<IOptions<ApiClientOptions>>().Value;
        http.BaseAddress = new Uri(options.BaseUrl.EndsWith('/') ? options.BaseUrl : options.BaseUrl + "/");
        http.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
    }
}
