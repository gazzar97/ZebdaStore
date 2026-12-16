using Zebda.Application.Identity.Abstractions;

namespace Zebda.Application.Identity.Auth;

/// <summary>Customer password rules (D-055): 8–128 characters, no other rule; Arabic-Indic digits are compared as ASCII.</summary>
public static class CustomerPassword
{
    public const int MinLength = 8;

    public const int MaxLength = 128;

    /// <summary>
    /// Converts Arabic-Indic (<c>٠–٩</c>) and Extended Arabic-Indic (<c>۰–۹</c>) digits to ASCII so a password typed on an
    /// Arabic or a Latin keyboard matches. Nothing else changes (no trimming, no case folding).
    /// </summary>
    public static string Normalize(string password)
    {
        ArgumentNullException.ThrowIfNull(password);

        if (!password.Any(c => ArabicDigits.ToAscii(c) != c))
        {
            return password;
        }

        return string.Create(password.Length, password, static (buffer, source) =>
        {
            for (var i = 0; i < source.Length; i++)
            {
                buffer[i] = ArabicDigits.ToAscii(source[i]);
            }
        });
    }
}

/// <summary>Digit mapping shared by <see cref="OtpCode"/> and <see cref="CustomerPassword"/>.</summary>
internal static class ArabicDigits
{
    /// <returns>The ASCII digit for an Arabic-Indic or Extended Arabic-Indic digit; any other character unchanged.</returns>
    public static char ToAscii(char c) => c switch
    {
        >= '٠' and <= '٩' => (char)('0' + (c - '٠')),
        >= '۰' and <= '۹' => (char)('0' + (c - '۰')),
        _ => c,
    };
}

/// <summary>
/// The hash verified for an unknown phone or a customer without a password (same timing as a wrong password, docs/06
/// §2.1). Singleton: computed once per process, so that path costs one PBKDF2 verification like the others.
/// </summary>
internal sealed class CustomerDummyPasswordHash(IPasswordHasher passwordHasher)
{
    private readonly Lazy<string> _value = new(() => passwordHasher.Hash("zebda-dummy-customer-password-for-timing"), LazyThreadSafetyMode.ExecutionAndPublication);

    public string Value => _value.Value;
}
