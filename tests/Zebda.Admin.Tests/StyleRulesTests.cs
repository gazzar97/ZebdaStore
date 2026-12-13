using Zebda.Tests.Shared;

namespace Zebda.Admin.Tests;

/// <summary>DS A7, A8 (Admin): token-only <c>app.css</c>, no inline styling or hex colours in Razor/C# (docs/13 §13).</summary>
public sealed class StyleRulesTests
{
    private static readonly string Project = RepositoryRoot.File("src", "Zebda.Admin");

    [Fact]
    public void AppCss_UsesOnlyTokens_AndLogicalProperties()
    {
        var css = File.ReadAllText(Path.Combine(Project, "wwwroot", "app.css"));

        StyleRules.CssViolations(css, DesignTokens.Breakpoints).ShouldBeEmpty();
        css.ShouldContain("var(--z-");
    }

    [Fact]
    public void RazorFiles_HaveNoHexColoursOrInlineStyles()
    {
        var files = StyleRules.SourceFiles(Project, ".razor").ToList();
        files.ShouldNotBeEmpty();

        var violations = files.SelectMany(f => StyleRules.RazorViolations(File.ReadAllText(f)).Select(v => $"{Path.GetFileName(f)}: {v}"));

        violations.ShouldBeEmpty();
    }

    [Fact]
    public void CSharpFiles_HaveNoHexColourLiterals()
    {
        var violations = StyleRules.SourceFiles(Project, ".cs")
            .SelectMany(f => StyleRules.CSharpViolations(File.ReadAllText(f)).Select(v => $"{Path.GetFileName(f)}: {v}"));

        violations.ShouldBeEmpty();
    }

    [Fact]
    public void TemporaryPassword_HasNoLetterSpacing_AndStaysLtr()
    {
        var css = File.ReadAllText(Path.Combine(Project, "wwwroot", "app.css"));
        var rule = css[css.IndexOf(".temporary-password {", StringComparison.Ordinal)..];
        rule = rule[..rule.IndexOf('}', StringComparison.Ordinal)];

        rule.ShouldContain("direction: ltr;");
        rule.ShouldContain("font-family: var(--z-font-family-mono);");
        rule.ShouldNotContain("2px");
    }
}

/// <summary>Proves each style rule catches a bad sample and accepts a good one, so a green scan means something.</summary>
public sealed class StyleRulesSelfTests
{
    private static readonly IReadOnlySet<int> Breakpoints = new HashSet<int> { 600, 840, 1200, 1600 };

    private static IReadOnlyList<string> Css(string body) => StyleRules.CssViolations($".x {{ {body} }}", Breakpoints);

    [Theory]
    [InlineData("color: #fff;")]
    [InlineData("background: #FFF8F2;")]
    [InlineData("color: rgb(0, 0, 0);")]
    [InlineData("background-color: rgba(0, 0, 0, 0.5);")]
    [InlineData("color: hsl(10, 20%, 30%);")]
    [InlineData("color: red;")]
    [InlineData("border: 1px solid white;")]
    [InlineData("font-size: 14px;")]
    [InlineData("font-size: 1.4rem;")]
    [InlineData("font-family: monospace;")]
    [InlineData("font-family: \"Cairo\", sans-serif;")]
    [InlineData("padding: 10px 12px;")]
    [InlineData("padding: var(--z-space-3) 4px;")]
    [InlineData("margin-block-end: 8px;")]
    [InlineData("gap: 4px;")]
    [InlineData("border-radius: 0.5rem;")]
    [InlineData("box-shadow: 0 1px 2px black;")]
    [InlineData("line-height: 1.6;")]
    [InlineData("letter-spacing: 2px;")]
    [InlineData("letter-spacing: var(--z-space-1);")]
    [InlineData("color: inherit-ish;")]
    [InlineData("padding: calc(10px + 2px);")]
    [InlineData("left: 0;")]
    [InlineData("right: 0;")]
    [InlineData("margin-left: auto;")]
    [InlineData("margin-right: auto;")]
    [InlineData("padding-left: var(--z-space-4);")]
    [InlineData("padding-right: var(--z-space-4);")]
    [InlineData("border-left: var(--z-size-border-width) solid var(--z-color-outline);")]
    [InlineData("border-right: var(--z-size-border-width) solid var(--z-color-outline);")]
    [InlineData("text-align: left;")]
    [InlineData("text-align: right;")]
    [InlineData("float: right;")]
    [InlineData("border-top-left-radius: var(--z-radius-md);")]
    [InlineData("outline: 2px solid var(--z-color-primary);")]
    public void Css_BadDeclaration_IsReported(string declaration) => Css(declaration).ShouldNotBeEmpty();

    [Theory]
    [InlineData("color: var(--z-color-on-surface);")]
    [InlineData("background: var(--z-color-surface);")]
    [InlineData("background-color: transparent;")]
    [InlineData("font-family: var(--z-font-family);")]
    [InlineData("font-family: var(--z-font-family-mono);")]
    [InlineData("font-size: var(--z-type-body-large-size);")]
    [InlineData("padding: var(--z-space-3) var(--z-space-4);")]
    [InlineData("padding: 0;")]
    [InlineData("margin-inline: auto;")]
    [InlineData("margin: 0 auto;")]
    [InlineData("gap: var(--z-space-1);")]
    [InlineData("border-radius: var(--z-radius-full);")]
    [InlineData("box-shadow: none;")]
    [InlineData("box-shadow: var(--z-shadow-level1);")]
    [InlineData("line-height: var(--z-type-body-large-line-height);")]
    [InlineData("letter-spacing: 0;")]
    [InlineData("letter-spacing: var(--z-type-body-large-letter-spacing);")]
    [InlineData("inline-size: 100%;")]
    [InlineData("min-block-size: 100vh;")]
    [InlineData("border-block-end: var(--z-size-border-width) solid var(--z-color-outline-variant);")]
    [InlineData("border-inline-end: var(--z-size-border-width) solid var(--z-color-outline-variant);")]
    [InlineData("text-align: start;")]
    [InlineData("outline: calc(var(--z-size-border-width) * 2) solid var(--z-color-primary);")]
    [InlineData("background: color-mix(in srgb, var(--z-color-on-surface) calc(var(--z-state-hover-opacity) * 100%), transparent);")]
    [InlineData("direction: ltr;")]
    public void Css_TokenDeclaration_IsAccepted(string declaration) => Css(declaration).ShouldBeEmpty();

    [Theory]
    [InlineData("@media (min-width: 600px) { .x { color: var(--z-color-primary); } }", true)]
    [InlineData("@media (min-width: 840px) and (max-width: 1200px) { .x { color: var(--z-color-primary); } }", true)]
    [InlineData("@media (min-width: 768px) { .x { color: var(--z-color-primary); } }", false)]
    [InlineData("@media (min-width: 40rem) { .x { color: var(--z-color-primary); } }", false)]
    public void Css_MediaQueries_UseOnlyBreakpointTokens(string css, bool valid) =>
        StyleRules.CssViolations(css, Breakpoints).Count.ShouldBe(valid ? 0 : 1);

    [Fact]
    public void Css_CommentsAreIgnored() => StyleRules.CssViolations("/* color: #fff; left: 0 */ .x { color: var(--z-color-primary); }", Breakpoints).ShouldBeEmpty();

    [Theory]
    [InlineData("<div style=\"color: red\">x</div>")]
    [InlineData("<div style=\"margin-top: 4px\">x</div>")]
    [InlineData("<MudPaper Style=\"width: 100%\">x</MudPaper>")]
    [InlineData("<MudText Style=\"font-weight: 700\">x</MudText>")]
    [InlineData("<span class=\"x\" data-color=\"#FFAA00\">x</span>")]
    [InlineData("<div class=\"x\">#fff</div>")]
    [InlineData("<div data-c=\"rgb(0,0,0)\">x</div>")]
    public void Razor_BadMarkup_IsReported(string razor) => StyleRules.RazorViolations(razor).ShouldNotBeEmpty();

    [Theory]
    [InlineData("<MudText Typo=\"Typo.h6\" Color=\"Color.Primary\" Class=\"mb-4\">زبدة</MudText>")]
    [InlineData("<a href=\"#main\">x</a>")]
    [InlineData("<div class=\"auth-card pa-6\">x</div>")]
    public void Razor_TokenMarkup_IsAccepted(string razor) => StyleRules.RazorViolations(razor).ShouldBeEmpty();

    [Theory]
    [InlineData("var c = \"#775A0B\";", 1)]
    [InlineData("var c = \"#775A0BFF\";", 1)]
    [InlineData("var c = ZebdaTokens.Colors.Primary;", 0)]
    [InlineData("#region Theme", 0)]
    public void CSharp_HexLiterals_AreReported(string code, int count) => StyleRules.CSharpViolations(code).Count.ShouldBe(count);
}

/// <summary>AC 24: the popover radius follow-up and the catalog image sizes come from tokens.</summary>
public sealed class CatalogStyleRulesTests
{
    private static readonly string Css = File.ReadAllText(Path.Combine(RepositoryRoot.File("src", "Zebda.Admin"), "wwwroot", "app.css"));

    private static string Rule(string selector)
    {
        var start = Css.IndexOf(selector + " {", StringComparison.Ordinal);
        start = start >= 0 ? start : Css.IndexOf(selector + ",", StringComparison.Ordinal);
        start.ShouldBeGreaterThanOrEqualTo(0, selector);
        var rule = Css[start..];
        return rule[..rule.IndexOf('}', StringComparison.Ordinal)];
    }

    [Fact]
    public void MudPopover_UsesTheSmallRadius_AfterThePaperRule()
    {
        var paper = Css.IndexOf(".mud-paper", StringComparison.Ordinal);
        var popover = Css.IndexOf(".mud-popover {", StringComparison.Ordinal);

        paper.ShouldBeGreaterThanOrEqualTo(0);
        popover.ShouldBeGreaterThan(paper);
        Rule(".mud-popover").ShouldContain("border-radius: var(--z-radius-xs);");
    }

    [Fact]
    public void SmallRowButtons_KeepThe48pxTouchTarget()
    {
        var rule = Rule(".category-row .mud-button-root");
        rule.ShouldContain("min-block-size: var(--z-size-min-touch-target);");
        foreach (var selector in new[] { ".mud-table .mud-button-root,", ".image-tile .mud-button-root,", ".category-row .mud-button-root {" })
        {
            Css.ShouldContain(selector);
        }

        // Every Razor file with a small MudButton renders it inside one of the covered containers.
        var files = StyleRules.SourceFiles(RepositoryRoot.File("src", "Zebda.Admin"), ".razor")
            .Where(f => System.Text.RegularExpressions.Regex.IsMatch(File.ReadAllText(f), "<MudButton[^>]*Size=\"Size.Small\""))
            .ToList();
        files.Select(Path.GetFileName).ShouldBe(
            ["AdminUsers.razor", "AuditLogs.razor", "Categories.razor", "ProductEditor.razor", "Roles.razor", "ImageUploader.razor"],
            ignoreOrder: true);
        files.ShouldAllBe(f => File.ReadAllText(f).Contains("<MudTable") || File.ReadAllText(f).Contains("category-row") || File.ReadAllText(f).Contains("image-tile"));
    }

    [Theory]
    [InlineData(".product-thumbnail", "--z-size-thumbnail")]
    [InlineData(".category-thumbnail", "--z-size-thumbnail")]
    [InlineData(".image-preview", "--z-size-image-preview")]
    public void CatalogImages_UseTheSizeTokens(string selector, string token) => Rule(selector).ShouldContain($"var({token})");
}
