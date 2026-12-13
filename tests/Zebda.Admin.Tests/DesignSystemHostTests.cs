using System.Net;
using System.Text.RegularExpressions;

namespace Zebda.Admin.Tests;

/// <summary>DS A5, A6 (Admin): the Zebda.Ui tokens and Cairo font are served locally and linked in the right order.</summary>
public sealed partial class DesignSystemHostTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("/_content/Zebda.Ui/zebda-tokens.css", "text/css")]
    [InlineData("/_content/Zebda.Ui/fonts/cairo/Cairo-Variable.woff2", "font/woff2")]
    [InlineData("/_content/Zebda.Ui/fonts/cairo/OFL.txt", "text/plain")]
    public async Task ZebdaUiAssets_AreServed(string url, string contentType)
    {
        await using var factory = new AdminAppFactory();

        var response = await factory.Browser().GetAsync(url, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.ShouldBe(contentType);
    }

    [Fact]
    public async Task LoginPage_LinksTokensFirst_PreloadsTheFont_AndUsesNoExternalHost()
    {
        await using var factory = new AdminAppFactory();

        var html = await factory.Browser().GetHtmlAsync("/login");

        html.ShouldContain("<html lang=\"ar\" dir=\"rtl\">");
        var tokens = IndexOfStylesheet(html, "_content/Zebda.Ui/zebda-tokens");
        var mud = IndexOfStylesheet(html, "_content/MudBlazor/MudBlazor.min");
        var app = IndexOfStylesheet(html, "app");
        tokens.ShouldBeLessThan(mud);
        mud.ShouldBeLessThan(app);
        FontPreload().IsMatch(html).ShouldBeTrue("the Cairo woff2 must be preloaded (crossorigin, font/woff2)");
        html.ShouldNotContain("fonts.googleapis.com");
        html.ShouldNotContain("fonts.gstatic.com");
        ExternalAsset().Matches(html).Select(m => m.Value).ShouldBeEmpty();
    }

    [Fact]
    public async Task LinkedTokensStylesheet_ResolvesTheFontRelativeToItself()
    {
        await using var factory = new AdminAppFactory();
        var client = factory.Browser();
        var html = await client.GetHtmlAsync("/login");
        var href = StylesheetHref().Matches(html).Select(m => m.Groups["href"].Value).Single(h => h.Contains("zebda-tokens", StringComparison.Ordinal));

        var css = await client.GetStringAsync("/" + href, Ct);
        var font = new Uri(new Uri("http://localhost/" + href), Regex.Match(css, "url\\(\"(?<u>[^\"]+)\"\\)").Groups["u"].Value);

        (await client.GetAsync(font.AbsolutePath, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        font.AbsolutePath.ShouldBe("/_content/Zebda.Ui/fonts/cairo/Cairo-Variable.woff2");
    }

    private static int IndexOfStylesheet(string html, string prefix)
    {
        var match = StylesheetHref().Matches(html).FirstOrDefault(m => m.Groups["href"].Value.StartsWith(prefix + ".", StringComparison.Ordinal));
        match.ShouldNotBeNull($"stylesheet {prefix}.*.css not linked");
        return match.Index;
    }

    [GeneratedRegex("<link rel=\"stylesheet\" href=\"(?<href>[^\"]+\\.css)\"")]
    private static partial Regex StylesheetHref();

    [GeneratedRegex("<link rel=\"preload\" as=\"font\" type=\"font/woff2\" crossorigin(?:=\"\"|=\"anonymous\")? href=\"_content/Zebda.Ui/fonts/cairo/Cairo-Variable.woff2\"")]
    private static partial Regex FontPreload();

    [GeneratedRegex("<(?:link|script|img)[^>]+(?:href|src)=\"(?:https?:)?//[^\"]+\"", RegexOptions.IgnoreCase)]
    private static partial Regex ExternalAsset();
}
