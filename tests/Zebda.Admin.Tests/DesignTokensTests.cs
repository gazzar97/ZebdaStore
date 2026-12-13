using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using Zebda.Tests.Shared;
using Zebda.Ui;

namespace Zebda.Admin.Tests;

/// <summary>DS A2, A3, S2: the CSS and C# mirrors equal <c>design/tokens.json</c> — no wrong, missing or extra token.</summary>
public sealed partial class DesignTokensTests
{
    private static readonly string TokensCssPath = RepositoryRoot.File("src", "Zebda.Ui", "wwwroot", "zebda-tokens.css");

    private static string TokensCss => Comment().Replace(File.ReadAllText(TokensCssPath), string.Empty);

    [Fact]
    public void Css_DeclaresEveryCoveredToken_WithTheConvertedValue_AndNothingElse()
    {
        var root = RootBlock().Matches(TokensCss).ShouldHaveSingleItem().Groups["body"].Value;
        var declared = Variable().Matches(root).Select(m => (Name: m.Groups["name"].Value, Value: m.Groups["value"].Value.Trim())).ToList();

        declared.GroupBy(d => d.Name).Where(g => g.Count() > 1).Select(g => g.Key).ShouldBeEmpty("duplicate custom properties");
        Regex.Replace(root, @"--[a-z0-9-]+\s*:[^;]+;", string.Empty).Trim().ShouldBeEmpty("only --z-* declarations belong in :root");

        declared.ToDictionary(d => d.Name, d => d.Value).ShouldMatch(DesignTokens.ExpectedCss(), "zebda-tokens.css");
    }

    [Fact]
    public void Css_ContainsOnlyTheFontFaceAndRootBlocks()
    {
        var rest = FontFaceBlock().Replace(RootBlock().Replace(TokensCss, string.Empty), string.Empty);

        rest.Trim().ShouldBeEmpty("zebda-tokens.css may only contain @font-face and :root (docs/13 §2)");
    }

    [Fact]
    public void Css_FontFace_SelfHostsCairo_WithAWeightRange()
    {
        var fontFace = FontFaceBlock().Match(TokensCss).Value;

        fontFace.ShouldContain("font-family: \"Cairo\";");
        fontFace.ShouldContain("src: url(\"fonts/cairo/Cairo-Variable.woff2\") format(\"woff2\");");
        fontFace.ShouldContain("font-weight: 200 1000;");
        fontFace.ShouldContain("font-style: normal;");
        fontFace.ShouldContain("font-display: swap;");
        TokensCss.ShouldNotContain("http", Case.Insensitive);
    }

    [Fact]
    public void CSharp_EveryConstantEqualsTheJson_AndEveryCoveredKeyHasAConstant()
    {
        var actual = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var group in typeof(ZebdaTokens).GetNestedTypes(BindingFlags.Public))
        {
            foreach (var field in group.GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                (field.IsLiteral || field.IsInitOnly).ShouldBeTrue($"{group.Name}.{field.Name} must be const or static readonly");
                actual.Add($"{group.Name}.{field.Name}", Normalise(field.GetValue(null)));
            }

            group.GetProperties(BindingFlags.Public | BindingFlags.Static).ShouldBeEmpty($"{group.Name} must expose fields only");
        }

        actual.ShouldMatch(DesignTokens.ExpectedCSharp(), "ZebdaTokens.cs");
    }

    [Fact]
    public void Mirrors_CoverEverySectionOfTheJson()
    {
        var sections = DesignTokens.Root.EnumerateObject().Select(p => p.Name).ToList();

        // A new JSON section must be mapped (docs/13 §11.1) before it can be used; breakpoints are checked by StyleRulesTests.
        sections.ShouldBe(["schemaVersion", "meta", "color", "font", "typography", "space", "radius", "elevation", "shadow", "state", "size", "breakpoint"]);
        DesignTokens.Root.GetProperty("schemaVersion").GetInt32().ShouldBe(1);
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("extra")]
    [InlineData("wrong")]
    public void Comparison_Fails_OnMissingExtraOrWrongToken(string drift)
    {
        var expected = new Dictionary<string, string> { ["--z-color-primary"] = "#775A0B", ["--z-space-4"] = "16px" };
        var actual = new Dictionary<string, string>(expected);
        switch (drift)
        {
            case "missing":
                actual.Remove("--z-space-4");
                break;
            case "extra":
                actual["--z-color-purple"] = "#800080";
                break;
            default:
                actual["--z-color-primary"] = "#775A0C";
                break;
        }

        var error = Should.Throw<ShouldAssertException>(() => actual.ShouldMatch(expected, "mirror"));

        error.Message.ShouldContain(drift);
        Should.NotThrow(() => expected.ShouldMatch(new Dictionary<string, string>(expected), "mirror"));
    }

    [Theory]
    [InlineData("surfaceContainerLowest", "surface-container-lowest")]
    [InlineData("onPrimary", "on-primary")]
    [InlineData("24", "24")]
    [InlineData("brandWeight", "brand-weight")]
    public void Kebab_ConvertsJsonKeysToCssNames(string key, string css) => DesignTokens.Kebab(key).ShouldBe(css);

    [Fact]
    public void Conversions_FollowTheContract()
    {
        DesignTokens.ExpectedCss()["--z-type-display-large-size"].ShouldBe("3.5625rem");
        DesignTokens.ExpectedCss()["--z-type-body-medium-size"].ShouldBe("0.875rem");
        DesignTokens.ExpectedCss()["--z-type-body-large-size"].ShouldBe("1rem");
        DesignTokens.ExpectedCss()["--z-radius-full"].ShouldBe("9999px");
        DesignTokens.ExpectedCss()["--z-type-title-small-letter-spacing"].ShouldBe("0px");
        DesignTokens.ExpectedCss()["--z-font-family"].ShouldBe("\"Cairo\", \"Noto Kufi Arabic\", Tahoma, sans-serif");
        DesignTokens.ExpectedCss()["--z-font-family-mono"].ShouldBe("ui-monospace, Consolas, monospace");
    }

    private static string Normalise(object? value) => value switch
    {
        string s => s,
        double d => d.ToString(CultureInfo.InvariantCulture),
        string[] list => string.Join('|', list),
        TypeStyle t => string.Join('|', t.Size, t.Weight, t.LineHeight, t.LetterSpacing),
        _ => throw new ShouldAssertException($"unsupported token type {value?.GetType().Name ?? "null"}"),
    };

    [GeneratedRegex(@"/\*.*?\*/", RegexOptions.Singleline)]
    private static partial Regex Comment();

    [GeneratedRegex(@":root\s*\{(?<body>[^{}]*)\}")]
    private static partial Regex RootBlock();

    [GeneratedRegex(@"@font-face\s*\{[^{}]*\}")]
    private static partial Regex FontFaceBlock();

    [GeneratedRegex(@"(?<name>--z-[a-z0-9-]+)\s*:\s*(?<value>[^;]+);")]
    private static partial Regex Variable();
}
