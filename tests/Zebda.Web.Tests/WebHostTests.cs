using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Zebda.ApiClient;

namespace Zebda.Web.Tests;

/// <summary>AC 20: static SSR, RTL Arabic, no interactive render mode. DS A5, A6: Zebda.Ui assets served locally and linked first.</summary>
public partial class WebHostTests
{
    [Fact]
    public async Task Home_RendersStaticRtlArabicPage_WithServerUp()
    {
        await using var factory = CreateFactory(FakeApi.Up());

        var html = await factory.CreateClient().GetStringAsync("/", TestContext.Current.CancellationToken);

        html.ShouldContain("<html lang=\"ar\" dir=\"rtl\">");
        html.ShouldContain("الخادم يعمل");
        AssertStatusIcon(html, "up", "الخادم يعمل");
        html.ShouldNotContain("Blazor:{", Case.Sensitive);
        html.ShouldNotContain("\"type\":\"server\"", Case.Insensitive);
        html.ShouldNotContain("webassembly", Case.Insensitive);
    }

    [Fact]
    public async Task Home_ShowsServerDown_WhenApiFails()
    {
        await using var factory = CreateFactory(FakeApi.Down());

        var html = await factory.CreateClient().GetStringAsync("/", TestContext.Current.CancellationToken);

        html.ShouldContain("تعذّر الاتصال بالخادم");
        AssertStatusIcon(html, "down", "تعذّر الاتصال بالخادم");
    }

    [Fact]
    public async Task NoInteractiveRenderModeServices_AreRegistered()
    {
        await using var factory = CreateFactory(FakeApi.Up());

        var circuitServices = factory.Services.GetService<Microsoft.AspNetCore.Components.Server.Circuits.CircuitHandler>();

        circuitServices.ShouldBeNull();
        var response = await factory.CreateClient().GetAsync("/missing-page", TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(System.Net.HttpStatusCode.NotFound);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldContain("الصفحة غير موجودة");
    }

    [Theory]
    [InlineData("/_content/Zebda.Ui/zebda-tokens.css", "text/css")]
    [InlineData("/_content/Zebda.Ui/fonts/cairo/Cairo-Variable.woff2", "font/woff2")]
    [InlineData("/_content/Zebda.Ui/fonts/cairo/OFL.txt", "text/plain")]
    public async Task ZebdaUiAssets_AreServed(string url, string contentType)
    {
        await using var factory = CreateFactory(FakeApi.Up());

        var response = await factory.CreateClient().GetAsync(url, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(System.Net.HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.ShouldBe(contentType);
    }

    [Fact]
    public async Task Home_LinksTokensBeforeAppCss_PreloadsTheFont_AndUsesNoExternalHost()
    {
        await using var factory = CreateFactory(FakeApi.Up());

        var html = await factory.CreateClient().GetStringAsync("/", TestContext.Current.CancellationToken);

        html.ShouldContain("<html lang=\"ar\" dir=\"rtl\">");
        var stylesheets = StylesheetHref().Matches(html).Select(m => m.Groups["href"].Value).ToList();
        stylesheets.Count.ShouldBe(2);
        stylesheets[0].ShouldStartWith("_content/Zebda.Ui/zebda-tokens.");
        stylesheets[1].ShouldStartWith("app.");
        FontPreload().IsMatch(html).ShouldBeTrue("the Cairo woff2 must be preloaded (crossorigin, font/woff2)");
        html.ShouldNotContain("fonts.googleapis.com");
        html.ShouldNotContain("fonts.gstatic.com");
        ExternalAsset().Matches(html).Select(m => m.Value).ShouldBeEmpty();
    }

    /// <summary>DS Web design note 4: the status paragraph holds exactly one decorative icon next to its Arabic text.</summary>
    private static void AssertStatusIcon(string html, string state, string text)
    {
        var paragraph = StatusParagraph().Matches(html).ShouldHaveSingleItem();
        paragraph.Groups["state"].Value.ShouldBe(state);
        var content = paragraph.Groups["content"].Value;
        var icons = StatusIcon().Matches(content);
        icons.Count.ShouldBe(1);
        icons[0].Value.ShouldContain("aria-hidden=\"true\"");
        icons[0].Value.ShouldNotContain("width");
        icons[0].Value.ShouldNotContain("height");
        icons[0].Value.ShouldNotContain("style");
        content.ShouldContain(text);
    }

    [GeneratedRegex("<p class=\"api-status[^\"]*\" data-state=\"(?<state>[a-z]+)\">(?<content>.*?)</p>", RegexOptions.Singleline)]
    private static partial Regex StatusParagraph();

    [GeneratedRegex("<svg class=\"api-status__icon\"[^>]*>")]
    private static partial Regex StatusIcon();

    [GeneratedRegex("<link rel=\"stylesheet\" href=\"(?<href>[^\"]+\\.css)\"")]
    private static partial Regex StylesheetHref();

    [GeneratedRegex("<link rel=\"preload\" as=\"font\" type=\"font/woff2\" crossorigin(?:=\"\"|=\"anonymous\")? href=\"_content/Zebda.Ui/fonts/cairo/Cairo-Variable.woff2\"")]
    private static partial Regex FontPreload();

    [GeneratedRegex("<(?:link|script|img)[^>]+(?:href|src)=\"(?:https?:)?//[^\"]+\"", RegexOptions.IgnoreCase)]
    private static partial Regex ExternalAsset();

    private static WebApplicationFactory<Program> CreateFactory(IZebdaApiClient api) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ApiClient:BaseUrl", "http://api.test");
            builder.ConfigureTestServices(services => services.AddSingleton(api));
        });
}
