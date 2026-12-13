using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Zebda.ApiClient;

namespace Zebda.Admin.Tests;

/// <summary>The Admin host over a fake <see cref="IZebdaApiClient"/> (HTTP cookies, no API).</summary>
public sealed partial class AdminAppFactory : WebApplicationFactory<Program>
{
    public AdminAppFactory(IZebdaApiClient? api = null)
    {
        Api = api ?? FakeApi.Up();
    }

    public IZebdaApiClient Api { get; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        // Outside Development, RCL/package assets (_content/MudBlazor, _content/Zebda.Ui) need the static-web-assets manifest.
        builder.UseStaticWebAssets();
        builder.UseSetting("ApiClient:BaseUrl", "http://api.test");
        builder.UseSetting("AdminAuth:SecureCookie", "false");
        builder.ConfigureTestServices(services => services.AddSingleton(Api));
    }

    public HttpClient Browser() => CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });

    /// <summary>Posts the static-SSR login form (with its antiforgery token) and returns the response.</summary>
    public static async Task<HttpResponseMessage> PostFormAsync(HttpClient client, string url, string formName, IDictionary<string, string> fields)
    {
        var page = await client.GetStringAsync(url, TestContext.Current.CancellationToken);
        var token = AntiforgeryToken().Match(page).Groups[1].Value;
        token.ShouldNotBeNullOrEmpty();

        var content = new Dictionary<string, string>(fields) { ["_handler"] = formName, ["__RequestVerificationToken"] = token };
        return await client.PostAsync(url, new FormUrlEncodedContent(content), TestContext.Current.CancellationToken);
    }

    public static Task<HttpResponseMessage> LoginAsync(HttpClient client, string returnUrl = "/") =>
        PostFormAsync(
            client,
            "/login?returnUrl=" + Uri.EscapeDataString(returnUrl),
            "login",
            new Dictionary<string, string> { ["Input.Email"] = "owner@zebda.test", ["Input.Password"] = "Correct-Password-1" });

    /// <summary>Signs in through the login form with a fake successful API login.</summary>
    public async Task<HttpClient> SignedInAsync(bool mustChangePassword = false, params string[] permissions)
    {
        Api.AdminLoginAsync(Arg.Any<AdminLoginRequest>(), Arg.Any<CancellationToken>()).Returns(FakeApi.Auth(mustChangePassword, permissions));
        var client = Browser();
        var response = await LoginAsync(client);
        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        return client;
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryToken();
}

internal static class HttpTestExtensions
{
    /// <summary>Rendered HTML with entities decoded (Blazor encodes non-ASCII text from expressions).</summary>
    public static async Task<string> HtmlAsync(this HttpResponseMessage response) =>
        WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

    public static async Task<string> GetHtmlAsync(this HttpClient client, string url) =>
        await (await client.GetAsync(url, TestContext.Current.CancellationToken)).HtmlAsync();

    /// <summary>The redirect target as a local path; fails when it points to another host.</summary>
    public static string LocalRedirect(this HttpResponseMessage response)
    {
        var location = response.Headers.Location!;
        if (!location.IsAbsoluteUri)
        {
            return location.OriginalString;
        }

        location.Host.ShouldBe("localhost");
        return location.PathAndQuery;
    }
}
