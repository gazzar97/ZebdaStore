using Zebda.Domain.Common;

namespace Zebda.Domain.Ordering;

/// <summary>Order error codes of 06 §1.1 («Checkout, order and customer error codes»).</summary>
public static class OrderErrors
{
    public const string ValidationFailedCode = "common.validation_failed";

    public const string ValidationFailedTitle = "البيانات المُرسلة غير صحيحة";

    public static readonly Error CannotCancel =
        Error.Conflict("order.cannot_cancel", "لا يمكن إلغاء الطلب في حالته الحالية");

    public static readonly Error InvalidTransition =
        Error.Conflict("order.invalid_transition", "لا يمكن تغيير حالة الطلب بهذا الشكل");

    /// <summary>Generic <c>common.not_found</c> (also hides other customers' orders).</summary>
    public static readonly Error NotFound =
        Error.NotFound("common.not_found", "العنصر المطلوب غير موجود");

    /// <summary>The order rows of the 06 §1.1 table, in table order.</summary>
    public static IReadOnlyList<Error> All { get; } = [CannotCancel, InvalidTransition];

    /// <summary><c>common.validation_failed</c> for one field.</summary>
    public static Error Field(string field, string message) =>
        Error.ValidationField(ValidationFailedCode, ValidationFailedTitle, field, message);
}

/// <summary>
/// Checkout error codes of 06 §1.1 in check order. Every code except <see cref="CartEmpty"/> carries the fresh quote in
/// the Problem Details member <see cref="QuoteExtension"/> (codes marked <b>Q</b>).
/// </summary>
public static class CheckoutErrors
{
    public const string QuoteExtension = "quote";

    public static readonly Error CartEmpty =
        Error.Conflict("checkout.cart_empty", "سلتك فاضية، أضف منتجات الأول");

    public static readonly Error CartHasIssues =
        Error.Conflict("checkout.cart_has_issues", "بعض المنتجات في السلة غير متاحة، راجع السلة");

    public static readonly Error PromoInvalid =
        Error.Unprocessable("pricing.promo_invalid", "كود الخصم غير صالح");

    public static readonly Error PromoLimitReached =
        Error.Unprocessable("pricing.promo_limit_reached", "تم استخدام كود الخصم للحد الأقصى");

    public static readonly Error PromoNotApplicable =
        Error.Unprocessable("pricing.promo_not_applicable", "كود الخصم لا ينطبق على هذا الطلب");

    public static readonly Error PromoNotCombinable =
        Error.Unprocessable("pricing.promo_not_combinable", "لا يمكن استخدام كود الخصم مع العروض الحالية");

    public static readonly Error BelowMinimumOrder =
        Error.Conflict("checkout.below_minimum_order", "إجمالي الطلب أقل من الحد الأدنى");

    public static readonly Error PriceChanged =
        Error.Conflict("checkout.price_changed", "تغيّر إجمالي الطلب، راجع الإجمالي الجديد");

    public static readonly Error InsufficientStock =
        Error.Conflict("checkout.insufficient_stock", "بعض المنتجات نفدت أثناء تأكيد الطلب، راجع السلة");

    /// <summary>The locked customer is <c>Blocked</c> (same code and title as the access check, 06 §1.1 identity table).</summary>
    public static readonly Error CustomerBlocked =
        Error.Forbidden("customer.blocked", "تم إيقاف حسابك، تواصل مع خدمة العملاء");

    /// <summary>The locked customer is no longer <c>Active</c> (pending deletion, deleted or missing): like the access check.</summary>
    public static readonly Error Unauthorized =
        Error.Unauthorized("common.unauthorized", "يجب تسجيل الدخول أولاً");

    /// <summary>The order of this idempotency key already exists (<c>ux_orders_customer_idempotency_key</c>, D-047 takeover).</summary>
    public static readonly Error IdempotencyInProgress =
        Error.Conflict("common.idempotency_in_progress", "الطلب نفسه ما زال قيد التنفيذ، حاول بعد قليل");

    /// <summary>The checkout rows of the 06 §1.1 table, in table order.</summary>
    public static IReadOnlyList<Error> All { get; } =
    [
        CartEmpty, CartHasIssues, PromoInvalid, PromoLimitReached, PromoNotApplicable, PromoNotCombinable, BelowMinimumOrder,
        PriceChanged, InsufficientStock,
    ];

    /// <summary>Whether <paramref name="error"/> is a <b>Q</b> code (its response carries <c>quote</c>).</summary>
    public static bool CarriesQuote(Error error) =>
        error is not null && error.Code != CartEmpty.Code && All.Any(e => e.Code == error.Code);
}
