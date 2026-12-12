using Zebda.ApiClient;

namespace Zebda.Admin.Components.Shared;

/// <summary>
/// The discount and window inputs shared by the promotion and promo-code editors (docs/09 A10, A11): value as a percent
/// (≤ 2 decimals → basis points) or EGP (≤ 2 decimals → piastres), optional EGP minimum and maximum (maximum only for
/// percent), Cairo start/end → UTC. Field errors use the API's camelCase keys; the API re-validates every rule.
/// </summary>
public sealed class MarketingForm
{
    public const string PercentError = "أدخل نسبة من 0.01 إلى 100 بحد أقصى رقمين عشريين";
    public const string RequiredDate = "أدخل تاريخ البداية";

    public DiscountType DiscountType { get; set; } = DiscountType.Percent;

    public string? Value { get; set; }

    public string? MinSubtotal { get; set; }

    public string? MaxDiscount { get; set; }

    public string? StartsAt { get; set; }

    public string? EndsAt { get; set; }

    public bool IsStackable { get; set; }

    public static MarketingForm From(DiscountType type, long value, long? minSubtotal, long? maxDiscount, DateTimeOffset startsAt, DateTimeOffset? endsAt, bool isStackable) => new()
    {
        DiscountType = type,
        Value = type == DiscountType.Percent ? PercentFormat.ToInput(value) : MoneyFormat.ToEgpInput(value),
        MinSubtotal = minSubtotal is { } min ? MoneyFormat.ToEgpInput(min) : null,
        MaxDiscount = maxDiscount is { } max ? MoneyFormat.ToEgpInput(max) : null,
        StartsAt = PriceForm.ToCairoInput(startsAt),
        EndsAt = PriceForm.ToCairoInput(endsAt),
        IsStackable = isStackable,
    };

    /// <summary>Parses the inputs; adds field errors to <paramref name="problems"/>.</summary>
    public MarketingValues Build(IDictionary<string, string[]> problems)
    {
        ArgumentNullException.ThrowIfNull(problems);

        long value = 0;
        if (DiscountType == DiscountType.Percent)
        {
            if (PercentFormat.TryParse(Value, out var bp) && bp > 0)
            {
                value = bp;
            }
            else
            {
                problems["value"] = [PercentError];
            }
        }
        else if (!MoneyFormat.TryParseEgp(Value, out value))
        {
            problems["value"] = [PriceForm.AmountError];
        }

        var minSubtotal = OptionalAmount(MinSubtotal, "minSubtotal", problems);
        var maxDiscount = DiscountType == DiscountType.Percent ? OptionalAmount(MaxDiscount, "maxDiscount", problems) : null;

        DateTimeOffset? starts = null;
        if (string.IsNullOrWhiteSpace(StartsAt))
        {
            problems["startsAt"] = [RequiredDate];
        }
        else if (!PriceForm.TryParseCairoInput(StartsAt, out starts))
        {
            problems["startsAt"] = [PriceForm.DateError];
        }

        if (!PriceForm.TryParseCairoInput(EndsAt, out var ends))
        {
            problems["endsAt"] = [PriceForm.DateError];
        }

        return new MarketingValues(DiscountType, value, minSubtotal, maxDiscount, starts ?? default, ends, IsStackable);
    }

    private static long? OptionalAmount(string? text, string field, IDictionary<string, string[]> problems)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        if (MoneyFormat.TryParseEgp(text, out var piastres))
        {
            return piastres;
        }

        problems[field] = [PriceForm.AmountError];
        return null;
    }
}

/// <summary>Parsed discount and window: basis points or piastres, UTC instants.</summary>
public sealed record MarketingValues(
    DiscountType DiscountType,
    long Value,
    long? MinSubtotal,
    long? MaxDiscount,
    DateTimeOffset StartsAt,
    DateTimeOffset? EndsAt,
    bool IsStackable);
