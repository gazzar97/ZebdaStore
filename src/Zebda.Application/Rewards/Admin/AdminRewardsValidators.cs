using System.Globalization;
using FluentValidation;
using Zebda.Application.Common.Paging;
using Zebda.Application.Common.Validation;

namespace Zebda.Application.Rewards.Admin;

/// <summary><c>amount</c> not 0 and within the limit in both directions; <c>reason</c> 3–200 after trimming (06 §3.4).</summary>
public sealed class AdjustRewardsRequestValidator : AbstractValidator<AdjustRewardsRequest>
{
    private static readonly string MaxAmountEgp = (RewardAdjustmentLimits.MaxAmount / 100).ToString("N0", CultureInfo.InvariantCulture);

    public AdjustRewardsRequestValidator()
    {
        RuleFor(r => r.Amount)
            .NotEqual(0).WithMessage("المبلغ يجب ألا يساوي صفراً")
            .InclusiveBetween(-RewardAdjustmentLimits.MaxAmount, RewardAdjustmentLimits.MaxAmount).WithMessage($"المبلغ يجب ألا يزيد عن {MaxAmountEgp} جنيه");
        RuleFor(r => (r.Reason ?? string.Empty).Trim())
            .Length(RewardAdjustmentLimits.MinReasonLength, RewardAdjustmentLimits.MaxReasonLength)
            .WithMessage($"السبب مطلوب ويجب أن يكون بين {RewardAdjustmentLimits.MinReasonLength} و{RewardAdjustmentLimits.MaxReasonLength} حرف")
            .StorableText()
            .OverridePropertyName("reason");
    }
}

/// <summary>The paging rules of 06 §1.</summary>
public sealed class GetCustomerRewardLedgerQueryValidator : AbstractValidator<GetCustomerRewardLedgerQuery>
{
    public GetCustomerRewardLedgerQueryValidator()
    {
        RuleFor(q => q.Page).GreaterThanOrEqualTo(1).WithMessage("رقم الصفحة غير صحيح");
        RuleFor(q => q.PageSize).InclusiveBetween(1, Paging.MaxPageSize).WithMessage($"حجم الصفحة يجب أن يكون بين 1 و{Paging.MaxPageSize}");
    }
}
