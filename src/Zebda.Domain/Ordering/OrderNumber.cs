using System.Globalization;
using System.Text;

namespace Zebda.Domain.Ordering;

/// <summary>Order numbers <c>ZB-</c> + <c>nextval('ordering.order_number_seq')</c> (05 §3.5, D-050).</summary>
public static class OrderNumber
{
    public const string Prefix = "ZB-";

    /// <summary>The sequence's <c>START</c> value: the first order is <c>ZB-260001</c> (owner answer 1, 2026-12-13).</summary>
    public const long FirstSequenceValue = 260001;

    public static string Format(long sequenceValue)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sequenceValue);
        return Prefix + sequenceValue.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// The order-number prefix an admin search <paramref name="input"/> stands for (06 §3.3): <c>ZB-</c>-prefixed or
    /// all-digit text (Arabic-Indic digits accepted) → <c>ZB-</c> + digits; anything else → <c>null</c>.
    /// </summary>
    public static string? SearchPrefix(string? input)
    {
        var text = input?.Trim() ?? string.Empty;
        if (text.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))
        {
            text = text[Prefix.Length..];
        }

        if (text.Length == 0)
        {
            return null;
        }

        var digits = new StringBuilder(text.Length);
        foreach (var c in text)
        {
            var digit = c switch
            {
                >= '0' and <= '9' => c,
                >= '٠' and <= '٩' => (char)('0' + (c - '٠')),
                >= '۰' and <= '۹' => (char)('0' + (c - '۰')),
                _ => '\0',
            };
            if (digit == '\0')
            {
                return null;
            }

            digits.Append(digit);
        }

        return Prefix + digits;
    }
}
