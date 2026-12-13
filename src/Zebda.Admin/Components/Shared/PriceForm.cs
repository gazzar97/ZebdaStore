using System.Globalization;
using Zebda.ApiClient;

namespace Zebda.Admin.Components.Shared;

/// <summary>
/// Price inputs of the variant dialogs (docs/09 A03): amounts in EGP (≤ 2 decimals) → piastres, sale dates entered in
/// Cairo time (<c>datetime-local</c>) → UTC instants. The API re-validates every rule.
/// </summary>
public sealed class PriceForm
{
    public const string LocalInputFormat = "yyyy-MM-ddTHH:mm";
    public const string AmountError = "أدخل مبلغاً أكبر من صفر بحد أقصى رقمين عشريين";
    public const string DateError = "أدخل تاريخاً ووقتاً صحيحين";

    public string? Price { get; set; }

    public string? SalePrice { get; set; }

    public string? SaleStartsAt { get; set; }

    public string? SaleEndsAt { get; set; }

    public static PriceForm From(AdminVariantResponse variant)
    {
        ArgumentNullException.ThrowIfNull(variant);

        return new PriceForm
        {
            Price = MoneyFormat.ToEgpInput(variant.Price),
            SalePrice = variant.SalePrice is { } sale ? MoneyFormat.ToEgpInput(sale) : null,
            SaleStartsAt = ToCairoInput(variant.SaleStartsAt),
            SaleEndsAt = ToCairoInput(variant.SaleEndsAt),
        };
    }

    /// <summary>UTC instant → <c>yyyy-MM-ddTHH:mm</c> in Cairo time.</summary>
    public static string? ToCairoInput(DateTimeOffset? utc) =>
        utc is { } value ? TimeZoneInfo.ConvertTime(value, AdminFormat.Cairo).ToString(LocalInputFormat, CultureInfo.InvariantCulture) : null;

    /// <summary><c>yyyy-MM-ddTHH:mm[:ss]</c> in Cairo time → UTC instant.</summary>
    public static bool TryParseCairoInput(string? text, out DateTimeOffset? utc)
    {
        utc = null;
        if (string.IsNullOrWhiteSpace(text))
        {
            return true;
        }

        if (!DateTime.TryParseExact(text.Trim(), [LocalInputFormat, LocalInputFormat + ":ss"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var local))
        {
            return false;
        }

        utc = new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), AdminFormat.Cairo), TimeSpan.Zero);
        return true;
    }

    /// <summary>Parses all four inputs; field errors use the API's camelCase keys.</summary>
    public bool TryBuild(out PriceValues values, out FieldErrors errors)
    {
        var problems = new Dictionary<string, string[]>(StringComparer.Ordinal);
        long price = 0;
        long? sale = null;
        if (!MoneyFormat.TryParseEgp(Price, out price))
        {
            problems["price"] = [AmountError];
        }

        if (!string.IsNullOrWhiteSpace(SalePrice))
        {
            if (MoneyFormat.TryParseEgp(SalePrice, out var salePiastres))
            {
                sale = salePiastres;
            }
            else
            {
                problems["salePrice"] = [AmountError];
            }
        }

        if (!TryParseCairoInput(SaleStartsAt, out var starts))
        {
            problems["saleStartsAt"] = [DateError];
        }

        if (!TryParseCairoInput(SaleEndsAt, out var ends))
        {
            problems["saleEndsAt"] = [DateError];
        }

        values = new PriceValues(price, sale, starts, ends);
        errors = problems.Count == 0 ? FieldErrors.None : new FieldErrors(problems);
        return problems.Count == 0;
    }
}

/// <summary>Parsed price inputs: piastres and UTC instants.</summary>
public sealed record PriceValues(long Price, long? SalePrice, DateTimeOffset? SaleStartsAt, DateTimeOffset? SaleEndsAt);
