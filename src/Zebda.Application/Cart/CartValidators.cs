using FluentValidation;

namespace Zebda.Application.Cart;

public sealed class SetCartItemRequestValidator : AbstractValidator<SetCartItemRequest>
{
    public SetCartItemRequestValidator()
    {
        RuleFor(r => r.Quantity)
            .InclusiveBetween(Domain.Cart.Cart.MinQuantity, Domain.Cart.Cart.MaxQuantity)
            .WithMessage($"الكمية يجب أن تكون بين {Domain.Cart.Cart.MinQuantity} و{Domain.Cart.Cart.MaxQuantity}");
    }
}

public sealed class CartQuoteRequestValidator : AbstractValidator<CartQuoteRequest>
{
    public const int MaxPromoCodeLength = 40;

    public CartQuoteRequestValidator()
    {
        RuleFor(r => r.PromoCode)
            .MaximumLength(MaxPromoCodeLength)
            .WithMessage($"كود الخصم يجب ألا يزيد عن {MaxPromoCodeLength} حرفاً");
    }
}
