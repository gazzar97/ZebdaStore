using Zebda.Domain.Common;
using Zebda.Domain.Ordering;

namespace Zebda.Domain.Tests.Ordering;

public class OrderErrorsTests
{
    [Fact]
    public void Tables_MatchDocs06()
    {
        CheckoutErrors.All.Select(e => (e.Code, e.Type, e.Title)).ShouldBe(
        [
            ("checkout.cart_empty", ErrorType.Conflict, "سلتك فاضية، أضف منتجات الأول"),
            ("checkout.cart_has_issues", ErrorType.Conflict, "بعض المنتجات في السلة غير متاحة، راجع السلة"),
            ("pricing.promo_invalid", ErrorType.Unprocessable, "كود الخصم غير صالح"),
            ("pricing.promo_limit_reached", ErrorType.Unprocessable, "تم استخدام كود الخصم للحد الأقصى"),
            ("pricing.promo_not_applicable", ErrorType.Unprocessable, "كود الخصم لا ينطبق على هذا الطلب"),
            ("pricing.promo_not_combinable", ErrorType.Unprocessable, "لا يمكن استخدام كود الخصم مع العروض الحالية"),
            ("checkout.below_minimum_order", ErrorType.Conflict, "إجمالي الطلب أقل من الحد الأدنى"),
            ("checkout.price_changed", ErrorType.Conflict, "تغيّر إجمالي الطلب، راجع الإجمالي الجديد"),
            ("checkout.insufficient_stock", ErrorType.Conflict, "بعض المنتجات نفدت أثناء تأكيد الطلب، راجع السلة"),
        ]);
        OrderErrors.All.Select(e => (e.Code, e.Type, e.Title)).ShouldBe(
        [
            ("order.cannot_cancel", ErrorType.Conflict, "لا يمكن إلغاء الطلب في حالته الحالية"),
            ("order.invalid_transition", ErrorType.Conflict, "لا يمكن تغيير حالة الطلب بهذا الشكل"),
        ]);
        OrderErrors.NotFound.Code.ShouldBe("common.not_found");
        OrderErrors.NotFound.Type.ShouldBe(ErrorType.NotFound);
    }

    [Fact]
    public void QuoteCodes_AreAllButCartEmpty()
    {
        CheckoutErrors.CarriesQuote(CheckoutErrors.CartEmpty).ShouldBeFalse();
        CheckoutErrors.All.Skip(1).ShouldAllBe(e => CheckoutErrors.CarriesQuote(e));
        CheckoutErrors.CarriesQuote(OrderErrors.CannotCancel).ShouldBeFalse();
        CheckoutErrors.QuoteExtension.ShouldBe("quote");
    }

    [Fact]
    public void Field_IsAValidationErrorForOneField()
    {
        var error = OrderErrors.Field("addressId", "العنوان غير موجود");

        error.Code.ShouldBe("common.validation_failed");
        error.Type.ShouldBe(ErrorType.Validation);
        error.FieldErrors!["addressId"].ShouldBe(["العنوان غير موجود"]);
    }
}
