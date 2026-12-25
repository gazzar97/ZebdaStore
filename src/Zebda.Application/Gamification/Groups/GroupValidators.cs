using FluentValidation;
using Zebda.Application.Common.Paging;
using Zebda.Domain.Gamification;
using Zebda.Domain.Gamification.Groups;

namespace Zebda.Application.Gamification.Groups;

public sealed class CreateGroupOrderRequestValidator : AbstractValidator<CreateGroupOrderRequest>
{
    public CreateGroupOrderRequestValidator() => RuleFor(r => r.CampaignId).NotNull().WithMessage("اختر العرض");
}

/// <summary>Before the group is read, as in the cart; the aggregate checks the same limits again.</summary>
public sealed class SetGroupItemRequestValidator : AbstractValidator<SetGroupItemRequest>
{
    public SetGroupItemRequestValidator() => RuleFor(r => r.Quantity)
        .InclusiveBetween(GroupOrder.MinQuantity, GroupOrder.MaxQuantity)
        .WithMessage(GroupErrors.QuantityOutOfRange.FieldErrors!["quantity"][0]);
}

public sealed class ListMyGroupOrdersQueryValidator : AbstractValidator<ListMyGroupOrdersQuery>
{
    public ListMyGroupOrdersQueryValidator()
    {
        RuleFor(q => q.Status).Must(s => GroupOrderStatusFilter.TryParse(s, out _)).WithMessage("الحالة يجب أن تكون مفتوح أو تم تأكيده أو منتهي أو ملغي");
        RuleFor(q => q.Page).GreaterThanOrEqualTo(1).WithMessage("رقم الصفحة غير صحيح");
        RuleFor(q => q.PageSize).InclusiveBetween(1, Paging.MaxPageSize).WithMessage($"حجم الصفحة يجب أن يكون بين 1 و{Paging.MaxPageSize}");
    }
}
