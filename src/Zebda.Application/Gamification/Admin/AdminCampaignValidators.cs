using FluentValidation;
using Zebda.Application.Common.Paging;
using Zebda.Application.Common.Validation;

namespace Zebda.Application.Gamification.Admin;

public sealed class AdminListCampaignsQueryValidator : AbstractValidator<AdminListCampaignsQuery>
{
    private const int MaxQueryLength = 100;

    public AdminListCampaignsQueryValidator()
    {
        RuleFor(q => q.Q!)
            .MaximumLength(MaxQueryLength).WithMessage($"نص البحث يجب ألا يزيد عن {MaxQueryLength} حرف")
            .StorableText()
            .When(q => q.Q is not null);
        RuleFor(q => q.Status).Must(s => CampaignStatusFilter.TryParse(s, out _)).WithMessage("الحالة يجب أن تكون مسودة أو مجدولة أو نشطة أو موقوفة أو منتهية");
        RuleFor(q => q.Page).GreaterThanOrEqualTo(1).WithMessage("رقم الصفحة غير صحيح");
        RuleFor(q => q.PageSize).InclusiveBetween(1, Paging.MaxPageSize).WithMessage($"حجم الصفحة يجب أن يكون بين 1 و{Paging.MaxPageSize}");
    }
}
