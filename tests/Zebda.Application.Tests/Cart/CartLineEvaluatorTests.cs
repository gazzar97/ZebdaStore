using Zebda.Application.Cart;
using Zebda.Application.Catalog.Contracts;
using Zebda.Application.Pricing.Contracts;
using Zebda.Domain.Cart;

namespace Zebda.Application.Tests.Cart;

public sealed class CartLineEvaluatorTests
{
    [Fact]
    public void Unavailable_WinsOverStockAndMaxPerOrder()
    {
        var (availability, issue) = CartLineEvaluator.Evaluate(5, CartHandlerTests.Snapshot(stock: 0, maxPerOrder: 1, orderable: false));

        availability.ShouldBe(LineAvailability.Unavailable);
        issue.ShouldBe(new QuoteLineIssue(CartErrors.ItemUnavailable.Code, CartLineEvaluator.UnavailableMessage));
    }

    [Fact]
    public void NoStock_IsOutOfStock()
    {
        var (availability, issue) = CartLineEvaluator.Evaluate(1, CartHandlerTests.Snapshot(stock: 0, maxPerOrder: 1, status: CatalogStockStatus.OutOfStock));

        availability.ShouldBe(LineAvailability.OutOfStock);
        issue.ShouldBe(new QuoteLineIssue(CartErrors.ItemOutOfStock.Code, CartLineEvaluator.OutOfStockMessage));
    }

    [Fact]
    public void LessStockThanTheQuantity_IsInsufficientStock_WithoutRevealingTheStock()
    {
        var (availability, issue) = CartLineEvaluator.Evaluate(7, CartHandlerTests.Snapshot(stock: 3, maxPerOrder: 2));

        availability.ShouldBe(LineAvailability.InsufficientStock);
        issue!.Code.ShouldBe(CartErrors.ItemOutOfStock.Code);
        issue.Message.ShouldBe(CartLineEvaluator.InsufficientStockMessage);
        issue.Message.ShouldNotContain("3");
    }

    [Theory]
    [InlineData(CatalogStockStatus.Available, LineAvailability.Available)]
    [InlineData(CatalogStockStatus.LowStock, LineAvailability.LowStock)]
    public void OverMaxPerOrder_KeepsTheStockAvailability_WithAnIssue(CatalogStockStatus status, LineAvailability expected)
    {
        var (availability, issue) = CartLineEvaluator.Evaluate(4, CartHandlerTests.Snapshot(stock: 10, maxPerOrder: 3, status: status));

        availability.ShouldBe(expected);
        issue.ShouldBe(new QuoteLineIssue(CartErrors.MaxPerOrderExceeded.Code, "الكمية أكبر من الحد المسموح لهذا المنتج (3)"));
    }

    [Theory]
    [InlineData(CatalogStockStatus.Available, LineAvailability.Available)]
    [InlineData(CatalogStockStatus.LowStock, LineAvailability.LowStock)]
    public void HealthyLine_HasNoIssue(CatalogStockStatus status, LineAvailability expected)
    {
        var (availability, issue) = CartLineEvaluator.Evaluate(3, CartHandlerTests.Snapshot(stock: 3, maxPerOrder: 3, status: status));

        availability.ShouldBe(expected);
        issue.ShouldBeNull();
    }

    [Fact]
    public void NullSnapshot_Throws() =>
        Should.Throw<ArgumentNullException>(() => CartLineEvaluator.Evaluate(1, null!));
}
