using System.Text.RegularExpressions;

namespace Zebda.Application.Common.Correlation;

/// <summary>
/// Rules for the <c>X-Correlation-Id</c> header: an incoming value is accepted when it is 1–64 characters of
/// <c>[A-Za-z0-9._-]</c>; otherwise a new identifier is generated.
/// </summary>
public static partial class CorrelationIdRules
{
    public const string HeaderName = "X-Correlation-Id";

    public const int MaxLength = 64;

    public static bool IsValid(string? value) => value is not null && ValidPattern().IsMatch(value);

    /// <summary>Returns <paramref name="incoming"/> when valid, otherwise a newly generated identifier.</summary>
    public static string Resolve(string? incoming) => IsValid(incoming) ? incoming! : Generate();

    public static string Generate() => Guid.CreateVersion7().ToString("N");

    [GeneratedRegex("^[A-Za-z0-9._-]{1,64}$", RegexOptions.CultureInvariant)]
    private static partial Regex ValidPattern();
}
