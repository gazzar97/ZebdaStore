using System.Net.Http.Headers;
using Zebda.ApiClient;

namespace Zebda.Admin.Auth;

/// <summary>The admin session ended (refresh refused or session missing); the UI sends the user to the login page.</summary>
public sealed class AdminSessionExpiredException : Exception
{
    public AdminSessionExpiredException()
        : base("The admin session has expired.")
    {
    }

    public AdminSessionExpiredException(string message)
        : base(message)
    {
    }

    public AdminSessionExpiredException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>Calls <c>POST /admin/auth/refresh</c> without going through <see cref="AdminAuthHandler"/>.</summary>
public interface IAdminTokenRefresher
{
    Task<AdminAuthResponse> RefreshAsync(string refreshToken, CancellationToken cancellationToken);
}

/// <summary>Uses a plain named <see cref="HttpClient"/> (no auth handler) for the refresh call.</summary>
public sealed class AdminTokenRefresher(IHttpClientFactory httpClientFactory) : IAdminTokenRefresher
{
    public const string HttpClientName = "zebda-api-anonymous";

    public Task<AdminAuthResponse> RefreshAsync(string refreshToken, CancellationToken cancellationToken) =>
        new ZebdaApiClient(httpClientFactory.CreateClient(HttpClientName))
            .AdminRefreshAsync(new AdminRefreshRequest { RefreshToken = refreshToken }, cancellationToken);
}

/// <summary>
/// Attaches the current admin's access token to API calls and refreshes it once (single-flight per session) when it
/// is expired or expires within <see cref="RefreshMargin"/>. A refused refresh removes the session and throws
/// <see cref="AdminSessionExpiredException"/>. Login/refresh calls and anonymous requests pass through unchanged.
/// </summary>
public sealed class AdminAuthHandler(
    ICurrentAdminSession currentSession,
    IAdminSessionStore sessions,
    IAdminTokenRefresher refresher,
    TimeProvider timeProvider) : DelegatingHandler
{
    public static readonly TimeSpan RefreshMargin = TimeSpan.FromSeconds(60);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var path = request.RequestUri?.AbsolutePath ?? string.Empty;
        if (path.EndsWith("/admin/auth/login", StringComparison.Ordinal) || path.EndsWith("/admin/auth/refresh", StringComparison.Ordinal))
        {
            return await base.SendAsync(request, cancellationToken);
        }

        var sessionId = await currentSession.GetSessionIdAsync();
        if (sessionId is null)
        {
            return await base.SendAsync(request, cancellationToken);
        }

        var session = await GetFreshSessionAsync(sessionId, cancellationToken);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);
        return await base.SendAsync(request, cancellationToken);
    }

    /// <summary>Returns a session whose access token is valid for at least <see cref="RefreshMargin"/>.</summary>
    public async Task<AdminSession> GetFreshSessionAsync(string sessionId, CancellationToken cancellationToken)
    {
        var session = sessions.Get(sessionId) ?? throw new AdminSessionExpiredException();
        if (!NeedsRefresh(session))
        {
            return session;
        }

        var gate = sessions.GetRefreshLock(sessionId);
        await gate.WaitAsync(cancellationToken);
        try
        {
            // Another caller may have refreshed while this one waited.
            session = sessions.Get(sessionId) ?? throw new AdminSessionExpiredException();
            if (!NeedsRefresh(session))
            {
                return session;
            }

            AdminAuthResponse refreshed;
            try
            {
                refreshed = await refresher.RefreshAsync(session.RefreshToken, cancellationToken);
            }
            catch (ZebdaApiException ex) when (ex.StatusCode is 401 or 403)
            {
                sessions.Remove(sessionId);
                throw new AdminSessionExpiredException("The admin session could not be refreshed.", ex);
            }

            session = refreshed.ToSession(sessionId);
            sessions.Set(session);
            return session;
        }
        finally
        {
            gate.Release();
        }
    }

    private bool NeedsRefresh(AdminSession session) =>
        session.AccessTokenExpiresAt - timeProvider.GetUtcNow() <= RefreshMargin;
}
