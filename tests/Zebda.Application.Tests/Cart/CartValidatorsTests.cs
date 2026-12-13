using Zebda.Application.Cart;

namespace Zebda.Application.Tests.Cart;

public sealed class CartValidatorsTests
{
    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(999, true)]
    [InlineData(1000, false)]
    public void SetCartItem_QuantityRange(int quantity, bool valid)
    {
        var result = new SetCartItemRequestValidator().Validate(new SetCartItemRequest(quantity));

        result.IsValid.ShouldBe(valid);
        if (!valid)
        {
            result.Errors.Single().PropertyName.ShouldBe("Quantity");
            result.Errors.Single().ErrorMessage.ShouldBe("الكمية يجب أن تكون بين 1 و999");
        }
    }

    [Fact]
    public void Quote_PromoCodeLength()
    {
        var validator = new CartQuoteRequestValidator();

        validator.Validate(new CartQuoteRequest()).IsValid.ShouldBeTrue();
        validator.Validate(new CartQuoteRequest(new string('A', CartQuoteRequestValidator.MaxPromoCodeLength))).IsValid.ShouldBeTrue();
        validator.Validate(new CartQuoteRequest(new string('A', CartQuoteRequestValidator.MaxPromoCodeLength + 1))).IsValid.ShouldBeFalse();
    }
}
