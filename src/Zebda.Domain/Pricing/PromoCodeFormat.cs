using System.Text;

namespace Zebda.Domain.Pricing;

/// <summary>
/// Promo-code normalisation (05 §3.4): trimmed, every whitespace removed, Arabic-Indic and Extended Arabic-Indic digits
/// → ASCII, upper-case (invariant); valid codes are 3–20 characters of <c>[A-Z0-9]</c>.
/// </summary>
public static class PromoCodeFormat
{
    public const int MinLength = 3;
    public const int MaxLength = 20;

    /// <summary>Alphabet of generated codes (no 0/O, 1/I).</summary>
    public const string GeneratedAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    public const int GeneratedLength = 8;

    /// <summary>The normalised code, or <c>null</c> when the input is not a valid code.</summary>
    public static string? Normalize(string? input)
    {
        if (input is null)
        {
            return null;
        }

        var builder = new StringBuilder(input.Length);
        foreach (var c in input)
        {
            if (char.IsWhiteSpace(c))
            {
                continue;
            }

            builder.Append(c switch
            {
                >= '٠' and <= '٩' => (char)('0' + (c - '٠')),
                >= '۰' and <= '۹' => (char)('0' + (c - '۰')),
                _ => char.ToUpperInvariant(c),
            });
        }

        var code = builder.ToString();
        return code.Length is >= MinLength and <= MaxLength && code.All(c => c is (>= 'A' and <= 'Z') or (>= '0' and <= '9'))
            ? code
            : null;
    }
}
