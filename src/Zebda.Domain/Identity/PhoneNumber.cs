using System.Text;
using System.Text.RegularExpressions;
using Zebda.Domain.Common;

namespace Zebda.Domain.Identity;

/// <summary>
/// An Egyptian mobile number in E.164 form (<c>+201[0125]XXXXXXXX</c>). <see cref="Parse"/> implements the
/// normalisation of docs/06 §2.1.
/// </summary>
public sealed partial record PhoneNumber
{
    public const string InvalidMessage = "رقم الهاتف غير صحيح";

    private PhoneNumber(string e164)
    {
        E164 = e164;
    }

    /// <summary>e.g. <c>+201001234567</c>.</summary>
    public string E164 { get; }

    /// <summary>e.g. <c>+20 100 ••• 4567</c> — safe for logs and screens.</summary>
    public string Masked => $"+20 {E164.Substring(3, 3)} ••• {E164[^4..]}";

    /// <summary>
    /// Accepts <c>01…</c>, <c>+201…</c>, <c>201…</c> and <c>00201…</c>; ignores spaces and <c>-</c>; converts
    /// Arabic-Indic and Extended Arabic-Indic digits to ASCII.
    /// </summary>
    public static Result<PhoneNumber> Parse(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return Invalid();
        }

        var builder = new StringBuilder(input.Length);
        foreach (var c in input)
        {
            switch (c)
            {
                case ' ' or '-' or '\u00A0' or '\u200E' or '\u200F':
                    continue;
                case >= '٠' and <= '٩':
                    builder.Append((char)('0' + (c - '٠')));
                    break;
                case >= '۰' and <= '۹':
                    builder.Append((char)('0' + (c - '۰')));
                    break;
                default:
                    builder.Append(c);
                    break;
            }
        }

        var digits = builder.ToString();
        var normalised = digits switch
        {
            _ when digits.StartsWith("+20", StringComparison.Ordinal) => digits,
            _ when digits.StartsWith("0020", StringComparison.Ordinal) => "+" + digits[2..],
            _ when digits.StartsWith("20", StringComparison.Ordinal) => "+" + digits,
            _ when digits.StartsWith('0') => "+2" + digits,
            _ => digits,
        };

        return ValidPattern().IsMatch(normalised) ? new PhoneNumber(normalised) : Invalid();
    }

    public override string ToString() => Masked;

    private static Error Invalid() => IdentityErrors.Field("phone", InvalidMessage);

    [GeneratedRegex(@"^\+201[0125]\d{8}$", RegexOptions.CultureInvariant)]
    private static partial Regex ValidPattern();
}
