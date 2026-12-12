using FluentValidation;
using Zebda.Application.Catalog.Admin;
using Zebda.Application.Catalog.Browse;
using Zebda.Application.Common.Validation;
using Zebda.Domain.Catalog;

namespace Zebda.Application.Tests.Catalog;

public class CatalogValidatorsTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 12, 10, 0, 0, TimeSpan.Zero);

    private static string[] Keys<T>(IValidator<T> validator, T value) =>
        ValidationErrorFormatter.ToErrorDictionary(validator.Validate(value).Errors).Keys.ToArray();

    [Fact]
    public void Category_NameAndSlug()
    {
        var validator = new CategoryRequestValidator();

        Keys(validator, new CategoryRequest("ألبان", "dairy-eggs")).ShouldBeEmpty();
        Keys(validator, new CategoryRequest("ألبان", "   ")).ShouldBeEmpty();
        Keys(validator, new CategoryRequest(" ا ", "Dairy Eggs")).ShouldBe(["name", "slug"], ignoreOrder: true);
        Keys(validator, new CategoryRequest(new string('ب', 51))).ShouldBe(["name"]);
    }

    [Fact]
    public void Reorder_RequiresDistinctIds()
    {
        var id = Guid.NewGuid();
        var validator = new ReorderCategoriesRequestValidator();

        Keys(validator, new ReorderCategoriesRequest(null, [id, Guid.NewGuid()])).ShouldBeEmpty();
        Keys(validator, new ReorderCategoriesRequest(null, [id, id])).ShouldBe(["categoryIds"]);
        Keys(validator, new ReorderCategoriesRequest(null, null!)).ShouldBe(["categoryIds"]);
    }

    [Fact]
    public void Product_NameDescriptionCategory()
    {
        var validator = new ProductRequestValidator();

        Keys(validator, new ProductRequest("جبنة بيضاء", Guid.NewGuid(), "وصف")).ShouldBeEmpty();
        Keys(validator, new ProductRequest("ج", Guid.Empty, new string('x', 2001))).ShouldBe(["name", "categoryId", "description"], ignoreOrder: true);
    }

    [Fact]
    public void ProductImages_AtMostTenDistinct()
    {
        var validator = new SetProductImagesRequestValidator();
        var id = Guid.NewGuid();

        Keys(validator, new SetProductImagesRequest([])).ShouldBeEmpty();
        Keys(validator, new SetProductImagesRequest([id, id])).ShouldBe(["imageIds"]);
        Keys(validator, new SetProductImagesRequest(Enumerable.Range(0, 11).Select(_ => Guid.NewGuid()).ToList())).ShouldBe(["imageIds"]);
        Keys(validator, new SetProductImagesRequest(null!)).ShouldBe(["imageIds"]);
    }

    [Fact]
    public void CreateVariant_AllFieldRules()
    {
        var validator = new CreateVariantRequestValidator();

        Keys(validator, new CreateVariantRequest("٥٠٠ جم", "CHE-500", 4500, 3900, Now, Now.AddDays(1))).ShouldBeEmpty();
        Keys(validator, new CreateVariantRequest("", "bad sku", 4500, LowStockThreshold: -1, MaxPerOrder: 1000))
            .ShouldBe(["name", "sku", "lowStockThreshold", "maxPerOrder"], ignoreOrder: true);
        Keys(validator, new CreateVariantRequest("x", "A", 0)).ShouldBe(["price"]);
        Keys(validator, new CreateVariantRequest("x", "A", 100_000_001)).ShouldBe(["price"]);
        Keys(validator, new CreateVariantRequest("x", "A", 4500, 4500)).ShouldBe(["salePrice"]);
        Keys(validator, new CreateVariantRequest("x", "A", 4500, null, Now)).ShouldBe(["saleStartsAt"]);
        Keys(validator, new CreateVariantRequest("x", "A", 4500, null, null, Now)).ShouldBe(["saleEndsAt"]);
        Keys(validator, new CreateVariantRequest("x", "A", 4500, 4000, Now, Now)).ShouldBe(["saleEndsAt"]);
        Keys(validator, new CreateVariantRequest(new string('x', 51), "A", 4500)).ShouldBe(["name"]);
    }

    [Fact]
    public void UpdateVariantAndPrice()
    {
        Keys(new UpdateVariantRequestValidator(), new UpdateVariantRequest("x", "A", 5, null, 0)).ShouldBeEmpty();
        Keys(new UpdateVariantRequestValidator(), new UpdateVariantRequest("x", "A", 100_001, 0, -1))
            .ShouldBe(["lowStockThreshold", "maxPerOrder", "sortOrder"], ignoreOrder: true);
        Keys(new SetVariantPriceRequestValidator(), new SetVariantPriceRequest(4500, 3900)).ShouldBeEmpty();
        Keys(new SetVariantPriceRequestValidator(), new SetVariantPriceRequest(4500, 5000)).ShouldBe(["salePrice"]);
    }

    [Fact]
    public void StockAdjustment_UsesTheDomainRules()
    {
        var validator = new StockAdjustmentRequestValidator();

        Keys(validator, new StockAdjustmentRequest(24, StockMovementReason.Restock)).ShouldBeEmpty();
        Keys(validator, new StockAdjustmentRequest(-1, StockMovementReason.Restock)).ShouldBe(["delta"]);
        Keys(validator, new StockAdjustmentRequest(1, StockMovementReason.Other)).ShouldBe(["note"]);
        Keys(validator, new StockAdjustmentRequest(1, StockMovementReason.OrderPlaced)).ShouldBe(["reason"]);
    }

    [Fact]
    public void PublicListing_QuerySortAndPaging()
    {
        var validator = new ListProductsQueryValidator();

        Keys(validator, new ListProductsQuery(Q: "جبنه", Sort: "priceasc")).ShouldBeEmpty();
        Keys(validator, new ListProductsQuery(Sort: "cheap")).ShouldBe(["sort"]);
        Keys(validator, new ListProductsQuery(Q: new string('a', 101))).ShouldBe(["q"]);
        Keys(validator, new ListProductsQuery(Page: 0, PageSize: 101)).ShouldBe(["page", "pageSize"], ignoreOrder: true);
    }

    [Fact]
    public void AdminListing_StockFilterAndMovementsPaging()
    {
        var validator = new AdminListProductsQueryValidator();

        Keys(validator, new AdminListProductsQuery(Stock: "LowStock")).ShouldBeEmpty();
        Keys(validator, new AdminListProductsQuery(Stock: " outofstock ")).ShouldBeEmpty();
        new AdminListProductsQuery(Stock: "outofstock").StockFilter.ShouldBe(StockStatus.OutOfStock);
        new AdminListProductsQuery().StockFilter.ShouldBeNull();
        Keys(validator, new AdminListProductsQuery(Stock: "2")).ShouldBe(["stock"]);
        Keys(validator, new AdminListProductsQuery(Stock: "Available")).ShouldBe(["stock"]);
        validator.Validate(new AdminListProductsQuery(Stock: "2")).Errors.Single().ErrorMessage
            .ShouldBe("حالة المخزون يجب أن تكون \"منخفض\" أو \"نفد\"");
        Keys(validator, new AdminListProductsQuery(Q: new string('a', 101), PageSize: 0)).ShouldBe(["q", "pageSize"], ignoreOrder: true);
        Keys(new ListStockMovementsQueryValidator(), new ListStockMovementsQuery(Guid.NewGuid(), 0, 20)).ShouldBe(["page"]);
    }

    [Theory]
    [InlineData(null, false, ProductSort.Newest)]
    [InlineData(null, true, ProductSort.Relevance)]
    [InlineData("PriceDesc", true, ProductSort.PriceDesc)]
    [InlineData("relevance", false, ProductSort.Newest)]
    public void ProductSorts_Effective(string? requested, bool hasText, ProductSort expected)
    {
        ProductSorts.TryParse(requested, out var parsed);
        ProductSorts.Effective(requested is null ? null : parsed, hasText).ShouldBe(expected);
    }

    [Fact]
    public void ProductSorts_ParseNamesOnly()
    {
        ProductSorts.TryParse("PRICEASC", out var sort).ShouldBeTrue();
        sort.ShouldBe(ProductSort.PriceAsc);
        ProductSorts.TryParse("2", out _).ShouldBeFalse();
        ProductSorts.TryParse("cheap", out _).ShouldBeFalse();
    }
}
