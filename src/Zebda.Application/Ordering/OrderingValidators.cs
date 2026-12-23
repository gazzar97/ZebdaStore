using FluentValidation;
using Zebda.Application.Common.Paging;
using Zebda.Application.Common.Validation;
using Zebda.Domain.Ordering;

namespace Zebda.Application.Ordering;

/// <summary><c>POST /orders</c> (06 §2.5): <c>addressId</c> and <c>expectedTotal</c> required; <c>promoCode</c> ≤ 40; <c>notes</c> ≤ 300.</summary>
public sealed class PlaceOrderRequestValidator : AbstractValidator<PlaceOrderRequest>
{
    public const int MaxPromoCodeLength = 40;

    public PlaceOrderRequestValidator()
    {
        RuleFor(r => r.AddressId).NotNull().WithMessage("اختر عنوان التوصيل");
        RuleFor(r => r.PromoCode).MaximumLength(MaxPromoCodeLength).WithMessage($"كود الخصم يجب ألا يزيد عن {MaxPromoCodeLength} حرف");
        RuleFor(r => Order.NormalizeNotes(r.Notes)).MaximumLength(Order.MaxNotesLength)
            .OverridePropertyName("notes")
            .WithMessage($"الملاحظات يجب ألا تزيد عن {Order.MaxNotesLength} حرف");
        RuleFor(r => r.ExpectedTotal).NotNull().WithMessage("الإجمالي المتوقع مطلوب")
            .GreaterThanOrEqualTo(0).WithMessage("الإجمالي المتوقع غير صحيح");
    }
}

/// <summary>Customer cancel: <c>reason</c> required, trimmed, 1–300.</summary>
public sealed class CancelOrderRequestValidator : AbstractValidator<CancelOrderRequest>
{
    public CancelOrderRequestValidator() => OrderingValidation.AddRequiredReason(this, r => r.Reason);
}

/// <summary>Admin cancel/return: <c>reason</c> required, trimmed, 1–300.</summary>
public sealed class AdminOrderReasonRequestValidator : AbstractValidator<AdminOrderReasonRequest>
{
    public AdminOrderReasonRequestValidator() => OrderingValidation.AddRequiredReason(this, r => r.Reason);
}

/// <summary>Admin forward step: <c>toStatus</c> one of the four forward statuses; <c>reason</c> optional ≤ 300.</summary>
public sealed class AdminChangeOrderStatusRequestValidator : AbstractValidator<AdminChangeOrderStatusRequest>
{
    public AdminChangeOrderStatusRequestValidator()
    {
        RuleFor(r => r.ToStatus)
            .Must((r, _) => r.Target is { } target && OrderStateMachine.IsForwardTarget(target))
            .WithMessage("الحالة الجديدة يجب أن تكون تم التأكيد أو جاري التحضير أو في الطريق أو تم التوصيل");
        RuleFor(r => (r.Reason ?? string.Empty).Trim()).MaximumLength(Order.MaxReasonLength)
            .OverridePropertyName("reason")
            .WithMessage($"السبب يجب ألا يزيد عن {Order.MaxReasonLength} حرف");
    }
}

public sealed class ListOrdersQueryValidator : AbstractValidator<ListOrdersQuery>
{
    public ListOrdersQueryValidator()
    {
        RuleFor(q => q.Status).Must(s => OrderStatusFilter.TryParse(s, out _)).WithMessage(OrderingValidation.StatusMessage);
        OrderingValidation.AddPaging(this, q => q.Page, q => q.PageSize);
    }
}

public sealed class AdminListOrdersQueryValidator : AbstractValidator<AdminListOrdersQuery>
{
    public const int MaxQueryLength = 100;

    public AdminListOrdersQueryValidator()
    {
        RuleFor(q => q.Status).Must(list => (list ?? []).All(s => OrderStatusFilter.TryParse(s, out var status) && status is not null))
            .WithMessage(OrderingValidation.StatusMessage);
        RuleFor(q => q.To).Must((q, to) => q.From is null || to is null || q.From < to)
            .WithMessage("تاريخ النهاية يجب أن يكون بعد تاريخ البداية");
        RuleFor(q => q.Q!)
            .Must(q => q.Trim().Length <= MaxQueryLength).WithMessage($"نص البحث يجب ألا يزيد عن {MaxQueryLength} حرف")
            .StorableText()
            .When(q => q.Q is not null);
        OrderingValidation.AddPaging(this, q => q.Page, q => q.PageSize);
    }
}

public sealed class AdminListCustomerOrdersQueryValidator : AbstractValidator<AdminListCustomerOrdersQuery>
{
    public AdminListCustomerOrdersQueryValidator() => OrderingValidation.AddPaging(this, q => q.Page, q => q.PageSize);
}

internal static class OrderingValidation
{
    public const string StatusMessage = "حالة الطلب غير صحيحة";

    public static void AddRequiredReason<T>(AbstractValidator<T> validator, Func<T, string?> reason) =>
        validator.RuleFor(r => (reason(r) ?? string.Empty).Trim())
            .NotEmpty().WithMessage("السبب مطلوب")
            .MaximumLength(Order.MaxReasonLength).WithMessage($"السبب يجب ألا يزيد عن {Order.MaxReasonLength} حرف")
            .OverridePropertyName("reason");

    public static void AddPaging<T>(AbstractValidator<T> validator, System.Linq.Expressions.Expression<Func<T, int>> page, System.Linq.Expressions.Expression<Func<T, int>> pageSize)
    {
        validator.RuleFor(page).GreaterThanOrEqualTo(1).WithMessage("رقم الصفحة غير صحيح");
        validator.RuleFor(pageSize).InclusiveBetween(1, Paging.MaxPageSize).WithMessage($"حجم الصفحة يجب أن يكون بين 1 و{Paging.MaxPageSize}");
    }
}
