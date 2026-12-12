using System.Globalization;

namespace Zebda.Admin.Components.Shared;

/// <summary>
/// The Admin money formatter (docs/13 §10): integer piastres → <c>1,250.00 ج.م</c> and EGP input → piastres.
/// Display/input conversion only; integer arithmetic, no floating point.
/// </summary>
public static class MoneyFormat
{
    public const string Currency = "ج.م";

    private const char LeftToRightIsolate = '\u2066';

    private const char PopDirectionalIsolate = '\u2069';

    /// <summary>
    /// <c>125000</c> → <c>1,250.00 ج.م</c>; a negative amount's signed number is isolated left-to-right with U+2066 LRI …
    /// U+2069 PDI so the minus stays in front of the digits in RTL text (docs/13 §10): <c>-500</c> → <c>"\u2066-5.00\u2069 ج.م"</c>.
    /// </summary>
    public static string Format(long piastres)
    {
        var negative = piastres < 0;
        var magnitude = negative ? (ulong)(-(piastres + 1)) + 1 : (ulong)piastres;
        var pounds = (magnitude / 100).ToString("#,0", CultureInfo.InvariantCulture);
        var fraction = (magnitude % 100).ToString("00", CultureInfo.InvariantCulture);
        return negative ? $"{LeftToRightIsolate}-{pounds}.{fraction}{PopDirectionalIsolate} {Currency}" : $"{pounds}.{fraction} {Currency}";
    }

    /// <summary>Formats a nullable amount; <c>null</c> → «—».</summary>
    public static string Format(long? piastres) => piastres is { } value ? Format(value) : "—";

    /// <summary>A price range or a single amount when both ends are equal.</summary>
    public static string Range(long? min, long? max) => (min, max) switch
    {
        (null, null) => "—",
        ({ } a, { } b) when a != b => $"{Format(a)} – {Format(b)}",
        _ => Format(min ?? max),
    };

    /// <summary>
    /// EGP text (Western or Arabic-Indic digits, <c>.</c> or <c>٫</c> separator, at most two decimals, &gt; 0) → piastres.
    /// </summary>
    public static bool TryParseEgp(string? text, out long piastres)
    {
        piastres = 0;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var normalized = new string(text.Trim().Select(c => c switch
        {
            >= '٠' and <= '٩' => (char)('0' + (c - '٠')),
            '٫' => '.',
            _ => c,
        }).ToArray());

        return decimal.TryParse(normalized, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value)
            && TryParseEgp(value, out piastres);
    }

    /// <summary>EGP amount with at most two decimals and &gt; 0 → piastres.</summary>
    public static bool TryParseEgp(decimal egp, out long piastres)
    {
        piastres = 0;
        if (egp <= 0 || egp > long.MaxValue / 100m)
        {
            return false;
        }

        var scaled = egp * 100;
        if (scaled != decimal.Truncate(scaled))
        {
            return false;
        }

        piastres = (long)scaled;
        return true;
    }

    /// <summary>Piastres → the EGP text shown in an input (<c>4550</c> → <c>45.50</c>).</summary>
    public static string ToEgpInput(long piastres) =>
        (piastres / 100m).ToString("0.00", CultureInfo.InvariantCulture);
}
