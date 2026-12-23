using FluentValidation;
using Zebda.Application.Common.Paging;

namespace Zebda.Application.Rewards.Customer;

/// <summary>The paging rules of <c>GET /orders</c>.</summary>
public sealed class ListMyRewardLedgerQueryValidator : AbstractValidator<ListMyRewardLedgerQuery>
{
    public ListMyRewardLedgerQueryValidator()
    {
        RuleFor(q => q.Page).GreaterThanOrEqualTo(1).WithMessage("رقم الصفحة غير صحيح");
        RuleFor(q => q.PageSize).InclusiveBetween(1, Paging.MaxPageSize).WithMessage($"حجم الصفحة يجب أن يكون بين 1 و{Paging.MaxPageSize}");
    }
}
