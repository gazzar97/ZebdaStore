using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Zebda.Tests.Shared;

/// <summary>
/// Reads the canonical <c>design/tokens.json</c> and converts it to the names and values each web mirror must have
/// (docs/13 §11.1, Task Spec DS "Contract"). Independent of the mirrors so a drifted mirror cannot test itself.
/// </summary>
internal static class DesignTokens
{
    private static readonly Lazy<JsonDocument> Document = new(() =>
        JsonDocument.Parse(System.IO.File.ReadAllText(RepositoryRoot.File("design", "tokens.json"))));

    public static JsonElement Root => Document.Value.RootElement;

    public static JsonElement Section(string name) => Root.GetProperty(name);

    /// <summary>All <c>breakpoint.*</c> values in px (allowed <c>@media</c> widths).</summary>
    public static IReadOnlySet<int> Breakpoints =>
        Section("breakpoint").EnumerateObject().Select(p => p.Value.GetInt32()).ToHashSet();

    /// <summary><c>surfaceContainerLow</c> → <c>surface-container-low</c>; numeric keys unchanged.</summary>
    public static string Kebab(string key)
    {
        var builder = new StringBuilder();
        foreach (var ch in key)
        {
            if (char.IsUpper(ch))
            {
                builder.Append('-').Append(char.ToLowerInvariant(ch));
            }
            else
            {
                builder.Append(ch);
            }
        }

        return builder.ToString();
    }

    /// <summary><c>surfaceContainerLow</c> → <c>SurfaceContainerLow</c>.</summary>
    public static string Pascal(string key) => char.ToUpperInvariant(key[0]) + key[1..];

    public static string Px(JsonElement value) => Number(value) + "px";

    /// <summary>px / 16 as rem without trailing zeros (<c>14</c> → <c>0.875rem</c>, <c>16</c> → <c>1rem</c>).</summary>
    public static string Rem(JsonElement px) => (px.GetDecimal() / 16m).ToString("0.######", CultureInfo.InvariantCulture) + "rem";

    public static string Number(JsonElement value) => value.GetDecimal().ToString(CultureInfo.InvariantCulture);

    public static string Hex(JsonElement value) => value.GetString()!.ToUpperInvariant();

    /// <summary><c>font.family</c> + <c>fallback</c> as a CSS stack: the primary family quoted, multi-word families quoted, others bare.</summary>
    public static string FontStack()
    {
        var font = Section("font");
        var fallback = font.GetProperty("fallback").EnumerateArray().Select(f => CssFamily(f.GetString()!));
        return string.Join(", ", [$"\"{font.GetProperty("family").GetString()}\"", .. fallback]);
    }

    public static string MonoStack() =>
        string.Join(", ", Section("font").GetProperty("monoFamily").EnumerateArray().Select(f => CssFamily(f.GetString()!)));

    public static string[] FontFamilyList()
    {
        var font = Section("font");
        return [font.GetProperty("family").GetString()!, .. font.GetProperty("fallback").EnumerateArray().Select(f => f.GetString()!)];
    }

    public static string[] MonoFamilyList() =>
        Section("font").GetProperty("monoFamily").EnumerateArray().Select(f => f.GetString()!).ToArray();

    /// <summary>The typography styles (objects), without the scalars such as <c>brandWeight</c>.</summary>
    public static IEnumerable<JsonProperty> TypeStyles() =>
        Section("typography").EnumerateObject().Where(p => p.Value.ValueKind == JsonValueKind.Object);

    /// <summary>Every CSS custom property <c>zebda-tokens.css</c> must declare, with its converted value (docs/13 §11.1 coverage).</summary>
    public static IReadOnlyDictionary<string, string> ExpectedCss()
    {
        var expected = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var color in Section("color").EnumerateObject())
        {
            expected.Add($"--z-color-{Kebab(color.Name)}", Hex(color.Value));
        }

        expected.Add("--z-font-family", FontStack());
        expected.Add("--z-font-family-mono", MonoStack());

        foreach (var entry in Section("typography").EnumerateObject())
        {
            var name = $"--z-type-{Kebab(entry.Name)}";
            if (entry.Value.ValueKind != JsonValueKind.Object)
            {
                expected.Add(name, Number(entry.Value));
                continue;
            }

            expected.Add($"{name}-size", Rem(entry.Value.GetProperty("size")));
            expected.Add($"{name}-weight", Number(entry.Value.GetProperty("weight")));
            expected.Add($"{name}-line-height", Number(entry.Value.GetProperty("height")));
            expected.Add($"{name}-letter-spacing", Px(entry.Value.GetProperty("letterSpacing")));
        }

        AddAll(expected, "space", "--z-space-", Px);
        AddAll(expected, "radius", "--z-radius-", Px);
        AddAll(expected, "shadow", "--z-shadow-", v => v.GetString()!);
        AddAll(expected, "state", "--z-state-", Number);
        AddAll(expected, "size", "--z-size-", Px);
        return expected;
    }

    /// <summary>
    /// Every <c>ZebdaTokens</c> member (<c>Group.Member</c>) with its converted value, normalised to a string:
    /// arrays joined with <c>|</c>, type styles as <c>size|weight|lineHeight|letterSpacing</c>, doubles invariant.
    /// </summary>
    public static IReadOnlyDictionary<string, string> ExpectedCSharp()
    {
        var expected = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var color in Section("color").EnumerateObject())
        {
            expected.Add($"Colors.{Pascal(color.Name)}", Hex(color.Value));
        }

        expected.Add("Font.Family", string.Join('|', FontFamilyList()));
        expected.Add("Font.Mono", string.Join('|', MonoFamilyList()));

        foreach (var style in TypeStyles())
        {
            var v = style.Value;
            expected.Add(
                $"Typography.{Pascal(style.Name)}",
                string.Join('|', Rem(v.GetProperty("size")), Number(v.GetProperty("weight")), Number(v.GetProperty("height")), Px(v.GetProperty("letterSpacing"))));
        }

        foreach (var radius in Section("radius").EnumerateObject())
        {
            expected.Add($"Radius.{Pascal(radius.Name)}", Px(radius.Value));
        }

        foreach (var shadow in Section("shadow").EnumerateObject())
        {
            expected.Add($"Shadows.{Pascal(shadow.Name)}", shadow.Value.GetString()!);
        }

        foreach (var state in Section("state").EnumerateObject())
        {
            expected.Add($"State.{Pascal(state.Name)}", state.Value.GetDouble().ToString(CultureInfo.InvariantCulture));
        }

        foreach (var size in Section("size").EnumerateObject())
        {
            expected.Add($"Sizes.{Pascal(size.Name)}", Px(size.Value));
        }

        return expected;
    }

    /// <summary>Fails listing every missing, extra and different token, so a mirror can neither drift nor grow on its own.</summary>
    public static void ShouldMatch(this IReadOnlyDictionary<string, string> actual, IReadOnlyDictionary<string, string> expected, string mirror)
    {
        var problems = new List<string>();
        problems.AddRange(expected.Keys.Except(actual.Keys).Order(StringComparer.Ordinal).Select(k => $"missing {k} (expected '{expected[k]}')"));
        problems.AddRange(actual.Keys.Except(expected.Keys).Order(StringComparer.Ordinal).Select(k => $"extra {k} = '{actual[k]}' (not in design/tokens.json)"));
        problems.AddRange(expected.Keys.Intersect(actual.Keys)
            .Where(k => !string.Equals(expected[k], actual[k], StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .Select(k => $"wrong {k}: '{actual[k]}', expected '{expected[k]}'"));

        problems.ShouldBeEmpty($"{mirror} differs from design/tokens.json:{Environment.NewLine}{string.Join(Environment.NewLine, problems)}");
    }

    private static string CssFamily(string family) => family.Contains(' ', StringComparison.Ordinal) ? $"\"{family}\"" : family;

    private static void AddAll(Dictionary<string, string> target, string section, string prefix, Func<JsonElement, string> convert)
    {
        foreach (var entry in Section(section).EnumerateObject())
        {
            target.Add(prefix + Kebab(entry.Name), convert(entry.Value));
        }
    }
}
