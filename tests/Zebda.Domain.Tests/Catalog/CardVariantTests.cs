using Zebda.Domain.Catalog;
using static Zebda.Domain.Tests.Catalog.CatalogTestData;

namespace Zebda.Domain.Tests.Catalog;

public class CardVariantTests
{
    [Fact]
    public void CheapestInStockActiveVariant_ByEffectivePrice()
    {
        var expensive = Variant(price: 5000, sku: "A");
        var onSale = Variant(price: 6000, salePrice: 4000, sku: "B");
        var cheapButOut = Variant(price: 1000, stock: 0, sku: "C");
        var cheapButInactive = Variant(price: 500, active: false, sku: "D");

        CardVariant.Select([expensive, onSale, cheapButOut, cheapButInactive], Now).ShouldBe(onSale);
    }

    [Fact]
    public void AllOutOfStock_FallsBackToAllActive()
    {
        var a = Variant(price: 3000, stock: 0, sku: "A");
        var b = Variant(price: 2000, stock: 0, sku: "B");

        CardVariant.Select([a, b], Now).ShouldBe(b);
    }

    [Fact]
    public void Ties_GoToTheLowestSortOrder()
    {
        var second = Variant(price: 3000, sortOrder: 1, sku: "A");
        var first = Variant(price: 3000, sortOrder: 0, sku: "B");

        CardVariant.Select([second, first], Now).ShouldBe(first);
    }

    [Fact]
    public void NoActiveVariant_IsNull()
    {
        CardVariant.Select([Variant(active: false)], Now).ShouldBeNull();
        CardVariant.Select([], Now).ShouldBeNull();
    }

    [Fact]
    public void ProductAvailability_IsTheBestStatus()
    {
        ProductAvailability.Best([StockStatus.OutOfStock, StockStatus.LowStock]).ShouldBe(StockStatus.LowStock);
        ProductAvailability.Best([StockStatus.OutOfStock, StockStatus.Available, StockStatus.LowStock]).ShouldBe(StockStatus.Available);
        ProductAvailability.Best([StockStatus.OutOfStock]).ShouldBe(StockStatus.OutOfStock);
        ProductAvailability.Best([]).ShouldBeNull();
    }
}
