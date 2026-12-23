using Zebda.Domain.Common;

namespace Zebda.Domain.Pricing;

/// <summary>
/// Field rules of promotions and promo codes (06 §3.5) that need no database; the entity factories and the
/// FluentValidation validators return the same field errors.
/// </summary>
public static class MarketingRules
{
    public const int MinNameLength = 2;
    public const int MaxNameLength = 100;
    public const int MaxTargets = 100;
    public const long MaxAmount = 100_000_000;
    public const int MaxPriority = 1000;
    public const int MaxUsageLimitTotal = 1_000_000;
    public const int MaxUsageLimitPerCustomer = 100;

    public static readonly string CodeMessage =
        $"الكود يجب أن يكون من {PromoCodeFormat.MinLength} إلى {PromoCodeFormat.MaxLength} حرفاً إنجليزياً أو رقماً بدون مسافات أو رموز";

    /// <summary>Trimmed name with inner whitespace runs collapsed.</summary>
    public static string NormalizeName(string? name) =>
        string.Join(' ', (name ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    public static IReadOnlyList<FieldError> ValidatePromotion(PromotionValues values)
    {
        ArgumentNullException.ThrowIfNull(values);

        var errors = new List<FieldError>();
        var name = NormalizeName(values.Name);
        if (name.Length is < MinNameLength or > MaxNameLength)
        {
            errors.Add(new("name", $"اسم العرض يجب أن يكون بين {MinNameLength} و{MaxNameLength} حرفاً"));
        }

        var targets = values.TargetIds ?? [];
        if (values.Scope == PromotionScope.Cart)
        {
            if (targets.Count > 0)
            {
                errors.Add(new("targetIds", "عرض السلة كاملة لا يحتاج أقساماً أو منتجات"));
            }
        }
        else if (targets.Count is 0 or > MaxTargets)
        {
            errors.Add(new("targetIds", $"اختر من 1 إلى {MaxTargets} {(values.Scope == PromotionScope.Product ? "منتج" : "قسم")}"));
        }
        else if (targets.Distinct().Count() != targets.Count)
        {
            errors.Add(new("targetIds", "العنصر مكرر في الاختيار"));
        }

        AddDiscountRules(errors, values.DiscountType, values.Value, values.MinSubtotal, values.MaxDiscount, values.StartsAt, values.EndsAt);
        if (values.Priority is < 0 or > MaxPriority)
        {
            errors.Add(new("priority", $"الأولوية يجب أن تكون بين 0 و{MaxPriority}"));
        }

        return errors;
    }

    /// <summary>Rules of a promo code; <paramref name="code"/> may be <c>null</c> (generated on create, unchanged on update).</summary>
    public static IReadOnlyList<FieldError> ValidatePromoCode(PromoCodeValues values)
    {
        ArgumentNullException.ThrowIfNull(values);

        var errors = new List<FieldError>();
        if (values.Code is not null && PromoCodeFormat.Normalize(values.Code) is null)
        {
            errors.Add(new("code", CodeMessage));
        }

        AddDiscountRules(errors, values.DiscountType, values.Value, values.MinSubtotal, values.MaxDiscount, values.StartsAt, values.EndsAt);
        if (values.UsageLimitTotal is < 1 or > MaxUsageLimitTotal)
        {
            errors.Add(new("usageLimitTotal", "الحد الأقصى للاستخدام يجب أن يكون بين 1 و1,000,000 أو بدون حد"));
        }

        if (values.UsageLimitPerCustomer is < 1 or > MaxUsageLimitPerCustomer)
        {
            errors.Add(new("usageLimitPerCustomer", $"عدد مرات الاستخدام لكل عميل يجب أن يكون بين 1 و{MaxUsageLimitPerCustomer}"));
        }

        return errors;
    }

    private static void AddDiscountRules(
        List<FieldError> errors,
        DiscountType type,
        long value,
        long? minSubtotal,
        long? maxDiscount,
        DateTimeOffset startsAt,
        DateTimeOffset? endsAt)
    {
        if (!Enum.IsDefined(type))
        {
            errors.Add(new("discountType", "نوع الخصم غير صحيح"));
        }
        else if (type == DiscountType.Percent && value is < 1 or > PricingMath.FullBp)
        {
            errors.Add(new("value", "نسبة الخصم يجب أن تكون بين 0.01% و100%"));
        }
        else if (type == DiscountType.Fixed && value is < 1 or > MaxAmount)
        {
            errors.Add(new("value", "قيمة الخصم يجب أن تكون أكبر من صفر ولا تزيد عن 1,000,000 جنيه"));
        }

        if (minSubtotal is < 1 or > MaxAmount)
        {
            errors.Add(new("minSubtotal", "الحد الأدنى يجب أن يكون أكبر من صفر ولا يزيد عن 1,000,000 جنيه"));
        }

        if (maxDiscount is { } max)
        {
            if (type != DiscountType.Percent)
            {
                errors.Add(new("maxDiscount", "الحد الأقصى للخصم متاح للخصم بالنسبة فقط"));
            }
            else if (max is < 1 or > MaxAmount)
            {
                errors.Add(new("maxDiscount", "الحد الأقصى للخصم يجب أن يكون أكبر من صفر ولا يزيد عن 1,000,000 جنيه"));
            }
        }

        if (startsAt == default)
        {
            errors.Add(new("startsAt", "تاريخ البداية مطلوب"));
        }
        else if (endsAt is { } ends && ends <= startsAt)
        {
            errors.Add(new("endsAt", "تاريخ النهاية يجب أن يكون بعد تاريخ البداية"));
        }
    }
}

/// <summary>Editable fields of a promotion (06 §3.5 request).</summary>
public sealed record PromotionValues(
    string Name,
    PromotionScope Scope,
    IReadOnlyList<Guid> TargetIds,
    DiscountType DiscountType,
    long Value,
    long? MinSubtotal,
    long? MaxDiscount,
    DateTimeOffset StartsAt,
    DateTimeOffset? EndsAt,
    int Priority,
    bool IsStackable);

/// <summary>Editable fields of a promo code (06 §3.5 request).</summary>
public sealed record PromoCodeValues(
    string? Code,
    DiscountType DiscountType,
    long Value,
    long? MinSubtotal,
    long? MaxDiscount,
    int? UsageLimitTotal,
    int UsageLimitPerCustomer,
    bool NewCustomersOnly,
    DateTimeOffset StartsAt,
    DateTimeOffset? EndsAt,
    bool IsStackable);
