using Zebda.Domain.Cart;

namespace Zebda.Domain.Tests.Cart;

public class CartTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 12, 10, 0, 0, TimeSpan.Zero);

    private static Zebda.Domain.Cart.Cart NewCart() => Zebda.Domain.Cart.Cart.Create(Guid.CreateVersion7(), Now);

    [Theory]
    [InlineData(0)]
    [InlineData(1000)]
    [InlineData(-1)]
    public void SetQuantity_RejectsQuantitiesOutside1To999(int quantity)
    {
        var error = NewCart().SetQuantity(Guid.CreateVersion7(), quantity, Now).Error;

        error.Code.ShouldBe("common.validation_failed");
        error.FieldErrors!.Keys.ShouldBe(["quantity"]);
    }

    [Fact]
    public void SetQuantity_AddsThenUpdatesTheLine()
    {
        var cart = NewCart();
        var variant = Guid.CreateVersion7();

        cart.SetQuantity(variant, 1, Now).IsSuccess.ShouldBeTrue();
        cart.SetQuantity(variant, 999, Now.AddMinutes(1)).IsSuccess.ShouldBeTrue();
        cart.SetQuantity(variant, 999, Now.AddMinutes(2)).IsSuccess.ShouldBeTrue();

        var item = cart.Items.ShouldHaveSingleItem();
        item.Quantity.ShouldBe(999);
        item.CartId.ShouldBe(cart.Id);
        item.AddedAt.ShouldBe(Now);
        item.UpdatedAt.ShouldBe(Now.AddMinutes(1));
        cart.UpdatedAt.ShouldBe(Now.AddMinutes(1));
    }

    [Fact]
    public void LineLimit_AppliesToNewLinesOnly()
    {
        var cart = NewCart();
        var variants = Enumerable.Range(0, 50).Select(_ => Guid.CreateVersion7()).ToList();
        variants.ForEach(v => cart.SetQuantity(v, 1, Now).IsSuccess.ShouldBeTrue());

        cart.SetQuantity(Guid.CreateVersion7(), 1, Now).Error.ShouldBe(CartErrors.LineLimitReached);
        cart.SetQuantity(variants[10], 7, Now).IsSuccess.ShouldBeTrue();
        cart.Items.Count.ShouldBe(50);
    }

    [Fact]
    public void Items_AreInCartOrder()
    {
        var cart = NewCart();
        var late = Guid.CreateVersion7();
        var early = Guid.CreateVersion7();

        cart.SetQuantity(late, 1, Now.AddMinutes(5));
        cart.SetQuantity(early, 1, Now);

        cart.Items.Select(i => i.VariantId).ShouldBe([early, late]);
        cart.Find(late).ShouldNotBeNull();
        cart.Find(Guid.CreateVersion7()).ShouldBeNull();
    }

    [Fact]
    public void Remove_And_Clear_AreIdempotent()
    {
        var cart = NewCart();
        var variant = Guid.CreateVersion7();
        cart.SetQuantity(variant, 2, Now);

        cart.Remove(Guid.CreateVersion7(), Now).ShouldBeFalse();
        cart.Remove(variant, Now.AddMinutes(1)).ShouldBeTrue();
        cart.UpdatedAt.ShouldBe(Now.AddMinutes(1));
        cart.Clear(Now).ShouldBeFalse();

        cart.SetQuantity(variant, 2, Now);
        cart.Clear(Now.AddMinutes(2)).ShouldBeTrue();
        cart.Items.ShouldBeEmpty();
    }
}
