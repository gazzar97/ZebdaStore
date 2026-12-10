using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using MudBlazor.Services;
using Zebda.Admin.Auth;
using Zebda.Admin.Components;
using Zebda.Admin.Components.Shared;
using Zebda.ApiClient;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents().AddInteractiveServerComponents();
builder.Services.AddMudServices();
builder.Services.AddAdminAuth(builder.Configuration);

var app = builder.Build();
AdminStartupLog.WarnIfCairoTimeZoneMissing(app.Logger);

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/error", createScopeForErrors: true);
}

app.UseStatusCodePagesWithReExecute("/not-found");
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

// Logout: revoke the API session, drop the server-side tokens and the cookie (form post with antiforgery token).
app.MapPost("/logout", async (HttpContext http, IZebdaApiClient api, IAdminSessionStore sessions) =>
    {
        if (http.Features.Get<IAntiforgeryValidationFeature>() is not { IsValid: true })
        {
            // A body keeps the status-code page re-execution (which would read the form) out of the way.
            return Results.Text("طلب غير صالح", "text/plain; charset=utf-8", statusCode: StatusCodes.Status400BadRequest);
        }

        try
        {
            await api.AdminLogoutAsync(http.RequestAborted);
        }
        catch (Exception ex) when (ex is ZebdaApiException or AdminSessionExpiredException or HttpRequestException)
        {
            // The local session ends regardless of the API outcome.
        }

        if (http.User.GetSessionId() is { } sessionId)
        {
            sessions.Remove(sessionId);
        }

        await http.SignOutAsync(AdminAuthSetup.Scheme);
        return Results.LocalRedirect("/login");
    })
    .RequireAuthorization()
    .WithMetadata(new RequireAntiforgeryTokenAttribute());

await app.RunAsync();

/// <summary>Entry point; partial so <c>WebApplicationFactory&lt;Program&gt;</c> can reference it.</summary>
public partial class Program;
