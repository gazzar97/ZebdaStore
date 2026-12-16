using Google.Apis.Auth.OAuth2;
using Microsoft.Extensions.Options;

namespace Zebda.Infrastructure.Notifications;

/// <summary>OAuth2 access token for FCM HTTP v1.</summary>
public interface IFcmAccessTokenSource
{
    Task<string> GetAccessTokenAsync(CancellationToken cancellationToken);
}

/// <summary>
/// Builds the Google service-account credential from <c>Notifications:Push:Fcm:ServiceAccountJson</c> <b>lazily on the
/// first send</b> (start-up never parses the JSON; the options validator stays syntactic) and lets it cache the access
/// token until shortly before expiry (Google.Apis.Auth refreshes thread-safely). One instance per process (singleton).
/// </summary>
public sealed class GoogleFcmAccessTokenSource : IFcmAccessTokenSource
{
    public const string Scope = "https://www.googleapis.com/auth/firebase.messaging";

    private readonly Lazy<ITokenAccess> _credential;

    public GoogleFcmAccessTokenSource(IOptions<NotificationsOptions> options)
        : this(options, httpClientFactory: null)
    {
    }

    /// <param name="httpClientFactory">Tests point the token endpoint at a fake handler.</param>
    internal GoogleFcmAccessTokenSource(IOptions<NotificationsOptions> options, Google.Apis.Http.IHttpClientFactory? httpClientFactory)
    {
        ArgumentNullException.ThrowIfNull(options);
        _credential = new Lazy<ITokenAccess>(
            () => Create(options.Value.Push.Fcm.ServiceAccountJson, httpClientFactory),
            LazyThreadSafetyMode.ExecutionAndPublication);
    }

    /// <summary>Whether the credential has been built (tests: nothing happens before the first send).</summary>
    public bool IsCredentialCreated => _credential.IsValueCreated;

    public Task<string> GetAccessTokenAsync(CancellationToken cancellationToken) =>
        _credential.Value.GetAccessTokenForRequestAsync(authUri: null, cancellationToken);

    private static ITokenAccess Create(string? json, Google.Apis.Http.IHttpClientFactory? httpClientFactory)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidOperationException("Notifications:Push:Fcm:ServiceAccountJson is empty.");
        }

        var credential = CredentialFactory.FromJson<ServiceAccountCredential>(json).ToGoogleCredential().CreateScoped(Scope);
        return httpClientFactory is null ? credential : credential.CreateWithHttpClientFactory(httpClientFactory);
    }
}
