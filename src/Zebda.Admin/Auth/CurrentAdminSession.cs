using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;

namespace Zebda.Admin.Auth;

/// <summary>Finds the signed-in admin's cookie session id for the current call.</summary>
public interface ICurrentAdminSession
{
    Task<string?> GetSessionIdAsync();
}

/// <summary>
/// Interactive circuits: the circuit's <see cref="AuthenticationStateProvider"/>; static SSR (login, change
/// password, prerendering, logout): the current <see cref="HttpContext"/>.
/// </summary>
public sealed class CurrentAdminSession(CircuitServicesAccessor circuit, IHttpContextAccessor httpContextAccessor) : ICurrentAdminSession
{
    public async Task<string?> GetSessionIdAsync()
    {
        ClaimsPrincipal? user = null;
        if (circuit.Services?.GetService<AuthenticationStateProvider>() is { } provider)
        {
            user = (await provider.GetAuthenticationStateAsync()).User;
        }

        user ??= httpContextAccessor.HttpContext?.User;
        return user?.Identity?.IsAuthenticated == true ? user.GetSessionId() : null;
    }
}
