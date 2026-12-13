using System.Text;

namespace Zebda.Domain.Catalog;

/// <summary>
/// Arabic search normalisation (docs/05 §1, D-038), used for <c>products.name_normalized</c> and for queries:
/// diacritics (U+064B–U+065F, U+0670) and tatweel (U+0640) removed; أ/إ/آ/ٱ → ا, ى → ي, ة → ه; Arabic-Indic and
/// Extended Arabic-Indic digits → ASCII; Latin lower-cased (invariant); whitespace runs → one space; trimmed.
/// </summary>
public static class ArabicText
{
    public static string Normalize(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(text.Length);
        var pendingSpace = false;
        foreach (var raw in text)
        {
            if (IsStripped(raw))
            {
                continue;
            }

            if (char.IsWhiteSpace(raw))
            {
                pendingSpace = builder.Length > 0;
                continue;
            }

            if (pendingSpace)
            {
                builder.Append(' ');
                pendingSpace = false;
            }

            builder.Append(Map(raw));
        }

        return builder.ToString();
    }

    /// <summary>The normalised text split on spaces (no empty tokens).</summary>
    public static IReadOnlyList<string> Tokens(string? text) =>
        Normalize(text).Split(' ', StringSplitOptions.RemoveEmptyEntries);

    /// <summary>Harakat and other marks U+064B–U+065F, superscript alef U+0670, tatweel U+0640.</summary>
    private static bool IsStripped(char c) => c is (>= 'ً' and <= 'ٟ') or 'ٰ' or 'ـ';

    private static char Map(char c) => c switch
    {
        // Alef with hamza above/below, alef with madda, alef wasla → bare alef.
        'أ' or 'إ' or 'آ' or 'ٱ' => 'ا',

        // Alef maksura → ya.
        'ى' => 'ي',

        // Ta marbuta → ha.
        'ة' => 'ه',

        // Arabic-Indic and Extended Arabic-Indic digits → ASCII.
        >= '٠' and <= '٩' => (char)('0' + (c - '٠')),
        >= '۰' and <= '۹' => (char)('0' + (c - '۰')),
        _ => char.ToLowerInvariant(c),
    };
}
