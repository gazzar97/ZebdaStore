using System.Net;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MudBlazor.Services;
using Zebda.Admin.Components.Shared;
using Zebda.ApiClient;

namespace Zebda.Admin.Tests;

/// <summary>bUnit context with MudBlazor, a fake API and <see cref="ApiCaller"/>.</summary>
public abstract class ComponentTestBase : BunitContext
{
    /// <summary>The browser-reachable API origin the image URLs are resolved against.</summary>
    protected const string PublicApi = "http://localhost:5080";

    protected ComponentTestBase()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddMudServices(options => options.SnackbarConfiguration.ShowTransitionDuration = 0);
        Services.AddSingleton<AntiforgeryStateProvider, NoAntiforgery>();
        Api = FakeApi.Up();
        Services.AddSingleton(Api);
        Services.AddSingleton(TimeProvider.System);
        Services.AddScoped<ApiCaller>();
        Services.AddSingleton(Microsoft.Extensions.Options.Options.Create(new ApiClientOptions { BaseUrl = "http://api:8080", PublicBaseUrl = PublicApi }));
        Services.AddSingleton<ApiImageUrls>();
    }

    internal IZebdaApiClient Api { get; }

    /// <summary>Signs in an admin holding <paramref name="permissions"/> (claims and the matching <c>perm:</c> policies).</summary>
    protected void SignInWith(params string[] permissions)
    {
        var auth = AddAuthorization();
        auth.SetAuthorized("مدير التجربة");
        auth.SetClaims(permissions.Select(p => new System.Security.Claims.Claim(Zebda.Admin.Auth.AdminClaims.Permission, p)).ToArray());
        auth.SetPolicies(permissions.Select(p => "perm:" + p).ToArray());
    }

    /// <summary>Renders <typeparamref name="T"/> next to the MudBlazor providers (dialogs, snackbars, popovers).</summary>
    protected IRenderedComponent<ProvidersHost> RenderWithProviders<T>()
        where T : IComponent =>
        Render<ProvidersHost>(p => p.AddChildContent<T>());

    /// <summary>Decoded text content of the whole rendered tree (Blazor entity-encodes non-ASCII text).</summary>
    protected static string TextOf(IRenderedComponent<ProvidersHost> host) => WebUtility.HtmlDecode(host.Markup);

    private sealed class NoAntiforgery : AntiforgeryStateProvider
    {
        public override AntiforgeryRequestToken? GetAntiforgeryToken() => null;
    }
}

/// <summary>Hosts the MudBlazor providers and the component under test in one render tree.</summary>
public sealed class ProvidersHost : ComponentBase
{
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenComponent<MudPopoverProvider>(0);
        builder.CloseComponent();
        builder.OpenComponent<MudDialogProvider>(1);
        builder.CloseComponent();
        builder.OpenComponent<MudSnackbarProvider>(2);
        builder.CloseComponent();
        builder.AddContent(3, ChildContent);
    }
}
