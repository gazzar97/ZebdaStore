using Zebda.Domain.Common;

namespace Zebda.Domain.Cart;

/// <summary>Cart error codes of 06 §1.1 («Cart &amp; pricing error codes») with their Arabic titles.</summary>
public static class CartErrors
{
    public static readonly Error ItemUnavailable =
        Error.Conflict("cart.item_unavailable", "هذا المنتج غير متاح حالياً");

    public static readonly Error ItemOutOfStock =
        Error.Conflict("cart.item_out_of_stock", "الكمية المطلوبة غير متوفرة حالياً");

    public static readonly Error MaxPerOrderExceeded =
        Error.Conflict("cart.max_per_order_exceeded", "تجاوزت الحد الأقصى المسموح به من هذا المنتج في الطلب الواحد");

    public static readonly Error LineLimitReached =
        Error.Conflict("cart.line_limit_reached", "وصلت للحد الأقصى لعدد المنتجات في السلة");

    /// <summary>Generic <c>common.not_found</c> (unknown variant).</summary>
    public static readonly Error NotFound =
        Error.NotFound("common.not_found", "العنصر المطلوب غير موجود");

    /// <summary>The cart rows of the 06 §1.1 table, in table order.</summary>
    public static IReadOnlyList<Error> All { get; } = [ItemUnavailable, ItemOutOfStock, MaxPerOrderExceeded, LineLimitReached];

    /// <summary><c>errors.quantity</c>: 1–999.</summary>
    public static Error QuantityOutOfRange { get; } = Error.ValidationField(
        "common.validation_failed",
        "البيانات المُرسلة غير صحيحة",
        "quantity",
        $"الكمية يجب أن تكون بين {Cart.MinQuantity} و{Cart.MaxQuantity}");
}
