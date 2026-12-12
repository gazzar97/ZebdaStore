using System.Globalization;

namespace Zebda.Admin.Components.Shared;

/// <summary>
/// Percent display/input for basis points (docs/09 A10, A13): <c>1250</c> → <c>12.5%</c>; input with at most two decimals,
/// 0–100 → basis points. The API re-validates every range.
/// </summary>
public static class PercentFormat
{
    public const int FullBp = 10_000;

    /// <summary><c>1000</c> → <c>10%</c>, <c>1250</c> → <c>12.5%</c>, <c>1255</c> → <c>12.55%</c>.</summary>
    public static string Format(long basisPoints) => $"{ToInput(basisPoints)}%";

    /// <summary>Basis points → the text shown in an input (<c>1250</c> → <c>12.5</c>).</summary>
    public static string ToInput(long basisPoints) =>
        (basisPoints / 100m).ToString("0.##", CultureInfo.InvariantCulture);

    /// <summary>Percent text (Western or Arabic-Indic digits, <c>.</c> or <c>٫</c>, ≤ 2 decimals, 0–100) → basis points.</summary>
    public static bool TryParse(string? text, out int basisPoints)
    {
        basisPoints = 0;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var normalized = new string(text.Trim().TrimEnd('%', '٪').Trim().Select(c => c switch
        {
            >= '٠' and <= '٩' => (char)('0' + (c - '٠')),
            '٫' => '.',
            _ => c,
        }).ToArray());

        if (!decimal.TryParse(normalized, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var percent) || percent > 100)
        {
            return false;
        }

        var scaled = percent * 100;
        if (scaled != decimal.Truncate(scaled))
        {
            return false;
        }

        basisPoints = (int)scaled;
        return true;
    }
}
