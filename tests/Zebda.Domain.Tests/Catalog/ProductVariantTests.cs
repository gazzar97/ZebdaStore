using Zebda.Domain.Catalog;
using Zebda.Domain.Common;
using static Zebda.Domain.Tests.Catalog.CatalogTestData;

namespace Zebda.Domain.Tests.Catalog;

public class ProductVariantTests
{
    [Fact]
    public void Create_IsActive_StockZero_VersionZero_SkuUpper()
    {
        var variant = ProductVariant.Create(Guid.NewGuid(), " ٥٠٠ جم ", " che-500 ", 4500, null, null, null, 5, 3, 0, Now).Value;

        variant.Name.ShouldBe("٥٠٠ جم");
        variant.Sku.ShouldBe("CHE-500");
        variant.StockQty.ShouldBe(0);
        variant.StockStatus.ShouldBe(StockStatus.OutOfStock);
        variant.Version.ShouldBe(0);
        variant.IsActive.ShouldBeTrue();
        variant.MaxPerOrder.ShouldBe(3);
        variant.ShouldBeAssignableTo<IAuditable>();
    }

    [Fact]
    public void Create_RejectsInvalidSkuAndPrices()
    {
        ProductVariant.Create(Guid.NewGuid(), "x", "bad sku", 4500, null, null, null, 5, null, 0, Now).Error.FieldErrors!.Keys.ShouldBe(["sku"]);
        ProductVariant.Create(Guid.NewGuid(), "x", "OK", 0, null, null, null, 5, null, 0, Now).Error.FieldErrors!.Keys.ShouldBe(["price"]);
    }

    [Theory]
    [InlineData(0L, null, false, false, "price")]
    [InlineData(100_000_001L, null, false, false, "price")]
    [InlineData(4500L, 4500L, false, false, "salePrice")]
    [InlineData(4500L, 0L, false, false, "salePrice")]
    [InlineData(4500L, null, true, false, "saleStartsAt")]
    [InlineData(4500L, null, false, true, "saleEndsAt")]
    public void PriceRules_ReportTheField(long price, long? sale, bool withStart, bool withEnd, string field)
    {
        var error = PriceRules.Validate(price, sale, withStart ? Now : null, withEnd ? Now.AddDays(1) : null);

        error.ShouldNotBeNull();
        error.Code.ShouldBe("common.validation_failed");
        error.FieldErrors!.Keys.ShouldBe([field]);
    }

    [Fact]
    public void PriceRules_StartMustBeBeforeEnd()
    {
        PriceRules.Validate(4500, 4000, Now, Now)!.FieldErrors!.Keys.ShouldBe(["saleEndsAt"]);
        PriceRules.Validate(4500, 4000, Now, Now.AddSeconds(1)).ShouldBeNull();
        PriceRules.Validate(100_000_000, 99_999_999, null, null).ShouldBeNull();
    }

    [Fact]
    public void SaleWindow_ActiveAtStart_InactiveAtEnd()
    {
        var variant = Variant(price: 4500, salePrice: 3900, startsAt: Now, endsAt: Now.AddDays(1));

        variant.IsSaleActive(Now.AddTicks(-1)).ShouldBeFalse();
        variant.IsSaleActive(Now).ShouldBeTrue();
        variant.EffectivePrice(Now).ShouldBe(3900);
        variant.ActiveSalePrice(Now).ShouldBe(3900);
        variant.IsSaleActive(Now.AddDays(1).AddTicks(-1)).ShouldBeTrue();
        variant.IsSaleActive(Now.AddDays(1)).ShouldBeFalse();
        variant.EffectivePrice(Now.AddDays(1)).ShouldBe(4500);
        variant.ActiveSalePrice(Now.AddDays(1)).ShouldBeNull();
    }

    [Fact]
    public void SaleWithoutDates_IsAlwaysActive_NoSale_NeverActive()
    {
        Variant(salePrice: 4000).IsSaleActive(Now.AddYears(5)).ShouldBeTrue();
        Variant().IsSaleActive(Now).ShouldBeFalse();
        Variant(price: 4500).EffectivePrice(Now).ShouldBe(4500);
    }

    [Fact]
    public void EveryAdminEdit_IncrementsVersion()
    {
        var variant = Variant();

        variant.Update("١ كجم", "sku-2", 7, 10, 2, Now).IsSuccess.ShouldBeTrue();
        variant.Version.ShouldBe(1);
        variant.Sku.ShouldBe("SKU-2");
        variant.LowStockThreshold.ShouldBe(7);
        variant.SortOrder.ShouldBe(2);

        variant.SetPrice(5000, 4500, null, Now.AddDays(2), Now).IsSuccess.ShouldBeTrue();
        variant.Version.ShouldBe(2);
        variant.SalePrice.ShouldBe(4500);

        variant.Deactivate(Now).ShouldBeTrue();
        variant.Version.ShouldBe(3);
        variant.Deactivate(Now).ShouldBeFalse();
        variant.Version.ShouldBe(3);
        variant.Activate(Now).ShouldBeTrue();
        variant.Version.ShouldBe(4);
    }

    [Fact]
    public void FailedEdits_DoNotChangeVersion()
    {
        var variant = Variant();

        variant.Update("x", "bad sku", 5, null, 0, Now).IsFailure.ShouldBeTrue();
        variant.SetPrice(4500, 5000, null, null, Now).IsFailure.ShouldBeTrue();

        variant.Version.ShouldBe(0);
    }

    [Theory]
    [InlineData(0, 5, StockStatus.OutOfStock)]
    [InlineData(1, 5, StockStatus.LowStock)]
    [InlineData(5, 5, StockStatus.LowStock)]
    [InlineData(6, 5, StockStatus.Available)]
    [InlineData(1, 0, StockStatus.Available)]
    public void StockStatus_Thresholds(int stock, int threshold, StockStatus expected)
    {
        StockStatusRules.Of(stock, threshold).ShouldBe(expected);
        Variant(stock: stock, threshold: threshold).StockStatus.ShouldBe(expected);
    }

    [Fact]
    public void StockQty_HasNoPublicSetter() =>
        typeof(ProductVariant).GetProperty(nameof(ProductVariant.StockQty))!.SetMethod!.IsPublic.ShouldBeFalse();
}
