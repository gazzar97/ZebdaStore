using System.Text.RegularExpressions;

namespace Zebda.Tests.Shared;

/// <summary>
/// The docs/13 §13 web bans as plain checks over source text (Task Spec DS A7, A8): token-only CSS with logical
/// properties and breakpoint media queries, no inline styling or hex colours in Razor, no hex colours in C#.
/// Each method returns human-readable violations; an empty list means compliant.
/// </summary>
internal static partial class StyleRules
{
    /// <summary>Properties whose value must be a token, <c>calc()</c>/<c>color-mix()</c> of tokens, or a neutral keyword.</summary>
    private static readonly HashSet<string> TokenOnlyProperties = new(StringComparer.Ordinal)
    {
        "font-size", "font-family", "padding", "margin", "gap", "row-gap", "column-gap", "border-radius",
        "box-shadow", "line-height", "letter-spacing", "color", "background", "background-color",
    };

    private static readonly HashSet<string> NeutralValues = new(StringComparer.Ordinal) { "0", "auto", "inherit", "none", "transparent", "100%" };

    private static readonly HashSet<string> PhysicalProperties = new(StringComparer.Ordinal)
    {
        "left", "right", "margin-left", "margin-right", "padding-left", "padding-right",
        "border-left", "border-right", "border-left-width", "border-right-width", "border-left-color", "border-right-color",
        "border-left-style", "border-right-style", "border-top-left-radius", "border-top-right-radius",
        "border-bottom-left-radius", "border-bottom-right-radius", "inset-left", "inset-right",
    };

    /// <summary>CSS Color Module level 4 named colours.</summary>
    private static readonly HashSet<string> NamedColors = new(StringComparer.OrdinalIgnoreCase)
    {
        "aliceblue", "antiquewhite", "aqua", "aquamarine", "azure", "beige", "bisque", "black", "blanchedalmond", "blue",
        "blueviolet", "brown", "burlywood", "cadetblue", "chartreuse", "chocolate", "coral", "cornflowerblue", "cornsilk",
        "crimson", "cyan", "darkblue", "darkcyan", "darkgoldenrod", "darkgray", "darkgreen", "darkgrey", "darkkhaki",
        "darkmagenta", "darkolivegreen", "darkorange", "darkorchid", "darkred", "darksalmon", "darkseagreen", "darkslateblue",
        "darkslategray", "darkslategrey", "darkturquoise", "darkviolet", "deeppink", "deepskyblue", "dimgray", "dimgrey",
        "dodgerblue", "firebrick", "floralwhite", "forestgreen", "fuchsia", "gainsboro", "ghostwhite", "gold", "goldenrod",
        "gray", "green", "greenyellow", "grey", "honeydew", "hotpink", "indianred", "indigo", "ivory", "khaki", "lavender",
        "lavenderblush", "lawngreen", "lemonchiffon", "lightblue", "lightcoral", "lightcyan", "lightgoldenrodyellow",
        "lightgray", "lightgreen", "lightgrey", "lightpink", "lightsalmon", "lightseagreen", "lightskyblue", "lightslategray",
        "lightslategrey", "lightsteelblue", "lightyellow", "lime", "limegreen", "linen", "magenta", "maroon",
        "mediumaquamarine", "mediumblue", "mediumorchid", "mediumpurple", "mediumseagreen", "mediumslateblue",
        "mediumspringgreen", "mediumturquoise", "mediumvioletred", "midnightblue", "mintcream", "mistyrose", "moccasin",
        "navajowhite", "navy", "oldlace", "olive", "olivedrab", "orange", "orangered", "orchid", "palegoldenrod", "palegreen",
        "paleturquoise", "palevioletred", "papayawhip", "peachpuff", "peru", "pink", "plum", "powderblue", "purple",
        "rebeccapurple", "red", "rosybrown", "royalblue", "saddlebrown", "salmon", "sandybrown", "seagreen", "seashell",
        "sienna", "silver", "skyblue", "slateblue", "slategray", "slategrey", "snow", "springgreen", "steelblue", "tan",
        "teal", "thistle", "tomato", "turquoise", "violet", "wheat", "white", "whitesmoke", "yellow", "yellowgreen",
    };

    public static IReadOnlyList<string> CssViolations(string css, IReadOnlySet<int> breakpoints)
    {
        var violations = new List<string>();
        var text = Comment().Replace(css, string.Empty);

        foreach (Match media in MediaQuery().Matches(text))
        {
            var query = media.Groups["query"].Value;
            foreach (Match width in MediaWidth().Matches(query))
            {
                if (width.Groups["unit"].Value != "px" || !breakpoints.Contains(int.Parse(width.Groups["value"].Value, System.Globalization.CultureInfo.InvariantCulture)))
                {
                    violations.Add($"@media width '{width.Value}' is not a breakpoint.* value in px");
                }
            }
        }

        foreach (Match block in RuleBody().Matches(text))
        {
            foreach (var raw in block.Groups["body"].Value.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var colon = raw.IndexOf(':', StringComparison.Ordinal);
                if (colon <= 0)
                {
                    continue;
                }

                var property = raw[..colon].Trim().ToLowerInvariant();
                var value = raw[(colon + 1)..].Replace("!important", string.Empty, StringComparison.OrdinalIgnoreCase).Trim();
                CheckDeclaration(property, value, violations);
            }
        }

        return violations;
    }

    public static IReadOnlyList<string> RazorViolations(string razor)
    {
        var violations = new List<string>();
        foreach (Match hex in RazorHexColor().Matches(razor))
        {
            violations.Add($"hex colour '{hex.Value}'");
        }

        foreach (Match function in ColorFunction().Matches(razor))
        {
            violations.Add($"colour function '{function.Value}'");
        }

        foreach (Match style in StyleAttribute().Matches(razor))
        {
            if (InlineStyleContent().IsMatch(style.Groups["value"].Value))
            {
                violations.Add($"inline style '{style.Value}'");
            }
        }

        return violations;
    }

    public static IReadOnlyList<string> CSharpViolations(string code) =>
        CSharpHexColor().Matches(code).Select(m => $"hex colour literal '{m.Value}'").ToList();

    /// <summary>Hand-written files of a project with the given extension (no <c>bin</c>/<c>obj</c>).</summary>
    public static IEnumerable<string> SourceFiles(string projectDirectory, string extension) =>
        Directory.EnumerateFiles(projectDirectory, "*" + extension, SearchOption.AllDirectories)
            .Where(f => !f.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Any(part => part is "bin" or "obj"));

    private static void CheckDeclaration(string property, string value, List<string> violations)
    {
        var declaration = $"{property}: {value}";

        if (PhysicalProperties.Contains(property)
            || (property is "text-align" or "float" or "clear" && value is "left" or "right"))
        {
            violations.Add($"physical (non-logical) declaration '{declaration}'");
        }

        var withoutTokens = TokenReference().Replace(value, "var()");
        if (HexColor().IsMatch(withoutTokens) || ColorFunction().IsMatch(withoutTokens)
            || Word().Matches(withoutTokens).Any(w => NamedColors.Contains(w.Value)))
        {
            violations.Add($"raw colour in '{declaration}'");
        }

        if (LengthLiteral().IsMatch(withoutTokens))
        {
            violations.Add($"length literal in '{declaration}' (use a --z-* token)");
        }

        if (property == "letter-spacing")
        {
            if (value != "0" && !LetterSpacingToken().IsMatch(value))
            {
                violations.Add($"letter spacing must be 0 or a --z-type-*-letter-spacing token (D-036): '{declaration}'");
            }

            return;
        }

        if (property == "font-family" && value is not ("var(--z-font-family)" or "var(--z-font-family-mono)" or "inherit"))
        {
            violations.Add($"font-family must be var(--z-font-family) or var(--z-font-family-mono): '{declaration}'");
            return;
        }

        var tokenOnly = TokenOnlyProperties.Contains(property)
            || property.StartsWith("padding-", StringComparison.Ordinal)
            || property.StartsWith("margin-", StringComparison.Ordinal)
            || (property.StartsWith("border-", StringComparison.Ordinal) && property.EndsWith("-radius", StringComparison.Ordinal));
        if (tokenOnly && !SplitTopLevel(value).All(IsAllowedPart))
        {
            violations.Add($"non-token value in '{declaration}'");
        }
    }

    private static bool IsAllowedPart(string part)
    {
        if (NeutralValues.Contains(part) || WholeToken().IsMatch(part))
        {
            return true;
        }

        if (!part.StartsWith("calc(", StringComparison.Ordinal) && !part.StartsWith("color-mix(", StringComparison.Ordinal))
        {
            return false;
        }

        if (!part.Contains("var(--z-", StringComparison.Ordinal))
        {
            return false;
        }

        var rest = TokenReference().Replace(part, string.Empty)
            .Replace("color-mix(", string.Empty, StringComparison.Ordinal)
            .Replace("calc(", string.Empty, StringComparison.Ordinal)
            .Replace("in srgb", string.Empty, StringComparison.Ordinal)
            .Replace("transparent", string.Empty, StringComparison.Ordinal);
        return CalcRemainder().IsMatch(rest);
    }

    /// <summary>Splits a value on top-level spaces and commas (not inside parentheses).</summary>
    private static IEnumerable<string> SplitTopLevel(string value)
    {
        var depth = 0;
        var start = 0;
        for (var i = 0; i <= value.Length; i++)
        {
            var ch = i < value.Length ? value[i] : ' ';
            depth += ch switch { '(' => 1, ')' => -1, _ => 0 };
            if (depth == 0 && (char.IsWhiteSpace(ch) || ch == ','))
            {
                if (i > start)
                {
                    yield return value[start..i];
                }

                start = i + 1;
            }
        }
    }

    [GeneratedRegex(@"/\*.*?\*/", RegexOptions.Singleline)]
    private static partial Regex Comment();

    [GeneratedRegex(@"@media(?<query>[^{]*)\{")]
    private static partial Regex MediaQuery();

    [GeneratedRegex(@"(?:min|max)-width\s*:\s*(?<value>\d+(?:\.\d+)?)(?<unit>[a-z%]*)")]
    private static partial Regex MediaWidth();

    [GeneratedRegex(@"\{(?<body>[^{}]*)\}")]
    private static partial Regex RuleBody();

    [GeneratedRegex(@"var\(--z-[a-z0-9-]+\)")]
    private static partial Regex TokenReference();

    [GeneratedRegex(@"^var\(--z-[a-z0-9-]+\)$")]
    private static partial Regex WholeToken();

    [GeneratedRegex(@"^var\(--z-type-[a-z-]+-letter-spacing\)$")]
    private static partial Regex LetterSpacingToken();

    [GeneratedRegex(@"^[\d\s.*/+%,()-]*$")]
    private static partial Regex CalcRemainder();

    [GeneratedRegex(@"#[0-9a-fA-F]{3,8}\b")]
    private static partial Regex HexColor();

    [GeneratedRegex(@"\b(?:rgba?|hsla?|hwb|lab|lch|oklab|oklch)\(", RegexOptions.IgnoreCase)]
    private static partial Regex ColorFunction();

    [GeneratedRegex(@"[a-zA-Z]+")]
    private static partial Regex Word();

    [GeneratedRegex(@"(?<![\w-])\d*\.?\d+(?:px|rem|em|pt)\b")]
    private static partial Regex LengthLiteral();

    [GeneratedRegex(@"#(?:[0-9a-fA-F]{8}|[0-9a-fA-F]{6}|[0-9a-fA-F]{3})\b")]
    private static partial Regex RazorHexColor();

    [GeneratedRegex(@"\bstyle\s*=\s*""(?<value>[^""]*)""", RegexOptions.IgnoreCase)]
    private static partial Regex StyleAttribute();

    [GeneratedRegex(@"color|background|font|margin|padding|width|height|px", RegexOptions.IgnoreCase)]
    private static partial Regex InlineStyleContent();

    [GeneratedRegex(@"#[0-9A-Fa-f]{6}(?:[0-9A-Fa-f]{2})?\b")]
    private static partial Regex CSharpHexColor();
}
