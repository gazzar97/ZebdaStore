using Zebda.Tests.Shared;

namespace Zebda.Web.Tests;

/// <summary>DS A7, A8 (Web): token-only <c>app.css</c>, no inline styling or hex colours in Razor/C# (docs/13 §13).</summary>
public sealed class StyleRulesTests
{
    private static readonly string Project = RepositoryRoot.File("src", "Zebda.Web");

    private static string AppCss => File.ReadAllText(Path.Combine(Project, "wwwroot", "app.css"));

    [Fact]
    public void AppCss_UsesOnlyTokens_LogicalProperties_AndBreakpointMediaQueries()
    {
        StyleRules.CssViolations(AppCss, DesignTokens.Breakpoints).ShouldBeEmpty();
        AppCss.ShouldContain("@media (min-width: 600px)");
    }

    [Fact]
    public void AppCss_Header_IsTheCreamSurface_WithTheBrandInPrimary()
    {
        var css = AppCss;

        Rule(css, ".site-header").ShouldContain("background: var(--z-color-surface);");
        Rule(css, ".site-header").ShouldContain("border-block-end: var(--z-size-border-width) solid var(--z-color-outline-variant);");
        Rule(css, ".brand").ShouldContain("color: var(--z-color-primary);");
        Rule(css, ".brand").ShouldContain("font-weight: var(--z-type-brand-weight);");
        Rule(css, ".api-status--up").ShouldContain("var(--z-color-success-container)");
        Rule(css, ".api-status--down").ShouldContain("var(--z-color-error-container)");
    }

    [Fact]
    public void RazorFiles_HaveNoHexColoursOrInlineStyles()
    {
        var files = StyleRules.SourceFiles(Project, ".razor").ToList();
        files.ShouldNotBeEmpty();

        files.SelectMany(f => StyleRules.RazorViolations(File.ReadAllText(f)).Select(v => $"{Path.GetFileName(f)}: {v}")).ShouldBeEmpty();
    }

    [Fact]
    public void CSharpFiles_HaveNoHexColourLiterals()
    {
        StyleRules.SourceFiles(Project, ".cs")
            .SelectMany(f => StyleRules.CSharpViolations(File.ReadAllText(f)).Select(v => $"{Path.GetFileName(f)}: {v}"))
            .ShouldBeEmpty();
    }

    private static string Rule(string css, string selector)
    {
        var start = css.IndexOf(selector + " {", StringComparison.Ordinal);
        start.ShouldBeGreaterThanOrEqualTo(0, $"rule {selector} missing");
        var body = css[start..];
        return body[..body.IndexOf('}', StringComparison.Ordinal)];
    }
}
