using System.Text.RegularExpressions;

namespace Zebda.Domain.Catalog;

/// <summary>Variant SKU: 1–40 characters of <c>[A-Za-z0-9._-]</c>, stored upper-case (docs/05 §3.2).</summary>
public static partial class Sku
{
    public const int MaxLength = 40;

    /// <summary>Trimmed, upper-cased (invariant) SKU, or <c>null</c> when it does not match the rule.</summary>
    public static string? Normalize(string? sku)
    {
        if (sku is null)
        {
            return null;
        }

        var normalized = sku.Trim().ToUpperInvariant();
        return Pattern().IsMatch(normalized) ? normalized : null;
    }

    public static bool IsValid(string? sku) => Normalize(sku) is not null;

    [GeneratedRegex(@"^[A-Z0-9._-]{1,40}$", RegexOptions.CultureInvariant)]
    private static partial Regex Pattern();
}
