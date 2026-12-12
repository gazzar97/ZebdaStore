using Zebda.Domain.Cart;
using Zebda.Domain.Common;
using Zebda.Domain.Pricing;

namespace Zebda.Domain.Tests.Pricing;

public class PricingErrorsTests
{
    [Fact]
    public void Tables_MatchDocs06()
    {
        PricingErrors.All.Select(e => (e.Code, e.Type)).ShouldBe(
        [
            ("pricing.code_taken", ErrorType.Conflict),
            ("pricing.status_transition_invalid", ErrorType.Conflict),
            ("pricing.not_editable", ErrorType.Conflict),
        ]);
        CartErrors.All.Select(e => (e.Code, e.Type)).ShouldBe(
        [
            ("cart.item_unavailable", ErrorType.Conflict),
            ("cart.item_out_of_stock", ErrorType.Conflict),
            ("cart.max_per_order_exceeded", ErrorType.Conflict),
            ("cart.line_limit_reached", ErrorType.Conflict),
        ]);
        PricingErrors.NotFound.Type.ShouldBe(ErrorType.NotFound);
        PricingErrors.PreconditionFailed.Type.ShouldBe(ErrorType.PreconditionFailed);
        CartErrors.NotFound.Type.ShouldBe(ErrorType.NotFound);
    }

    [Fact]
    public void Fields_GroupsMessagesPerField()
    {
        var error = PricingErrors.Fields([new("value", "أ"), new("value", "ب"), new("name", "ج")]);

        error.Code.ShouldBe("common.validation_failed");
        error.FieldErrors!["value"].ShouldBe(["أ", "ب"]);
        error.FieldErrors["name"].ShouldBe(["ج"]);
        Should.Throw<ArgumentNullException>(() => PricingErrors.Fields(null!));
    }

    [Fact]
    public void Rules_RejectNullValues()
    {
        Should.Throw<ArgumentNullException>(() => MarketingRules.ValidatePromotion(null!));
        Should.Throw<ArgumentNullException>(() => MarketingRules.ValidatePromoCode(null!));
        MarketingRules.NormalizeName(null).ShouldBe(string.Empty);
    }
}
