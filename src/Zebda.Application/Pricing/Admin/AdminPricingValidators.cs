using FluentValidation;
using Zebda.Application.Common.Paging;
using Zebda.Application.Common.Validation;
using Zebda.Domain.Common;
using Zebda.Domain.Pricing;

namespace Zebda.Application.Pricing.Admin;

/// <summary>06 §3.5 field rules (the same <see cref="MarketingRules"/> the entity applies).</summary>
public sealed class PromotionRequestValidator : AbstractValidator<PromotionRequest>
{
    public PromotionRequestValidator()
    {
        RuleFor(r => r).Custom((r, context) => PricingValidation.AddFieldErrors(context, MarketingRules.ValidatePromotion(r.ToValues())));
    }
}

public sealed class PromoCodeRequestValidator : AbstractValidator<PromoCodeRequest>
{
    public PromoCodeRequestValidator()
    {
        RuleFor(r => r).Custom((r, context) => PricingValidation.AddFieldErrors(context, MarketingRules.ValidatePromoCode(r.ToValues())));
    }
}

public sealed class AdminListPromotionsQueryValidator : AbstractValidator<AdminListPromotionsQuery>
{
    public AdminListPromotionsQueryValidator()
    {
        RuleFor(q => q.Q!)
            .MaximumLength(PricingValidation.MaxQueryLength).WithMessage($"نص البحث يجب ألا يزيد عن {PricingValidation.MaxQueryLength} حرف")
            .StorableText()
            .When(q => q.Q is not null);
        RuleFor(q => q.Status).Must(s => MarketingStatusFilter.TryParse(s, out _)).WithMessage(PricingValidation.StatusMessage);
        PricingValidation.AddPaging(this, q => q.Page, q => q.PageSize);
    }
}

public sealed class AdminListPromoCodesQueryValidator : AbstractValidator<AdminListPromoCodesQuery>
{
    public AdminListPromoCodesQueryValidator()
    {
        RuleFor(q => q.Q!)
            .MaximumLength(PricingValidation.MaxQueryLength).WithMessage($"نص البحث يجب ألا يزيد عن {PricingValidation.MaxQueryLength} حرف")
            .StorableText()
            .When(q => q.Q is not null);
        RuleFor(q => q.Status).Must(s => MarketingStatusFilter.TryParse(s, out _)).WithMessage(PricingValidation.StatusMessage);
        PricingValidation.AddPaging(this, q => q.Page, q => q.PageSize);
    }
}

internal static class PricingValidation
{
    public const int MaxQueryLength = 100;

    public const string StatusMessage = "الحالة يجب أن تكون مسودة أو نشط أو موقوف أو منتهي";

    public static void AddFieldErrors<T>(ValidationContext<T> context, IReadOnlyList<FieldError> errors)
    {
        foreach (var error in errors)
        {
            context.AddFailure(error.Field, error.Message);
        }
    }

    public static void AddPaging<T>(AbstractValidator<T> validator, System.Linq.Expressions.Expression<Func<T, int>> page, System.Linq.Expressions.Expression<Func<T, int>> pageSize)
    {
        validator.RuleFor(page).GreaterThanOrEqualTo(1).WithMessage("رقم الصفحة غير صحيح");
        validator.RuleFor(pageSize).InclusiveBetween(1, Paging.MaxPageSize).WithMessage($"حجم الصفحة يجب أن يكون بين 1 و{Paging.MaxPageSize}");
    }
}

public sealed class AdminListPromoCodeRedemptionsQueryValidator : AbstractValidator<AdminListPromoCodeRedemptionsQuery>
{
    public AdminListPromoCodeRedemptionsQueryValidator()
    {
        RuleFor(q => q.Status).Must(s => RedemptionStatusFilter.TryParse(s, out _)).WithMessage("الحالة يجب أن تكون مطبّق أو ملغي");
        PricingValidation.AddPaging(this, q => q.Page, q => q.PageSize);
    }
}
