using FluentValidation;
using Zebda.Application.Common.Paging;
using Zebda.Application.Common.Validation;
using Zebda.Domain.Identity;

namespace Zebda.Application.Identity.AdminCustomers;

/// <summary><c>GET /admin/customers</c>: valid <c>status</c>, <c>q</c> ≤ 100 after trimming, paging (06 §1, §3.4).</summary>
public sealed class AdminListCustomersQueryValidator : AbstractValidator<AdminListCustomersQuery>
{
    public const int MaxQueryLength = 100;

    public AdminListCustomersQueryValidator()
    {
        RuleFor(q => q.Status).Must(s => CustomerStatusFilter.TryParse(s, out _)).WithMessage("حالة العميل غير صحيحة");
        RuleFor(q => q.Q!)
            .Must(q => q.Trim().Length <= MaxQueryLength).WithMessage($"نص البحث يجب ألا يزيد عن {MaxQueryLength} حرف")
            .StorableText()
            .When(q => q.Q is not null);
        RuleFor(q => q.Page).GreaterThanOrEqualTo(1).WithMessage("رقم الصفحة غير صحيح");
        RuleFor(q => q.PageSize).InclusiveBetween(1, Paging.MaxPageSize).WithMessage($"حجم الصفحة يجب أن يكون بين 1 و{Paging.MaxPageSize}");
    }
}

/// <summary><c>POST /admin/customers/{id}/block</c>: <c>reason</c> required, 1–200 after trimming (06 §3.4).</summary>
public sealed class AdminBlockCustomerRequestValidator : AbstractValidator<AdminBlockCustomerRequest>
{
    public AdminBlockCustomerRequestValidator() =>
        RuleFor(r => (r.Reason ?? string.Empty).Trim())
            .NotEmpty().WithMessage("سبب الإيقاف مطلوب")
            .MaximumLength(Customer.MaxBlockedReasonLength).WithMessage($"سبب الإيقاف يجب ألا يزيد عن {Customer.MaxBlockedReasonLength} حرف")
            .StorableText()
            .OverridePropertyName("reason");
}
