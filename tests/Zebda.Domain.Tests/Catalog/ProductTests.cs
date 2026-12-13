using Zebda.Domain.Catalog;
using Zebda.Domain.Common;
using static Zebda.Domain.Tests.Catalog.CatalogTestData;

namespace Zebda.Domain.Tests.Catalog;

public class ProductTests
{
    private static Product New() => Product.Create("  جبنة   بيضاء ", "  طرية ", Guid.NewGuid(), Now);

    [Fact]
    public void Create_IsInactive_WithNormalisedNames()
    {
        var product = New();

        product.IsActive.ShouldBeFalse();
        product.Name.ShouldBe("جبنة بيضاء");
        product.NameNormalized.ShouldBe("جبنه بيضاء");
        product.Description.ShouldBe("طرية");
        product.Images.ShouldBeEmpty();
        product.ShouldBeAssignableTo<IAuditable>();
    }

    [Fact]
    public void Update_RecomputesNameNormalized()
    {
        var product = New();
        var category = Guid.NewGuid();

        product.Update("شاى", "   ", category, Now.AddMinutes(1));

        product.NameNormalized.ShouldBe("شاي");
        product.Description.ShouldBeNull();
        product.CategoryId.ShouldBe(category);
        product.UpdatedAt.ShouldBe(Now.AddMinutes(1));
    }

    [Fact]
    public void Activate_NeedsAnActiveVariant_AndIsIdempotent()
    {
        var product = New();

        var failed = product.Activate(hasActiveVariant: false, Now);
        failed.IsFailure.ShouldBeTrue();
        failed.Error.ShouldBe(CatalogErrors.ProductNotActivatable);
        product.IsActive.ShouldBeFalse();

        product.Activate(hasActiveVariant: true, Now).IsSuccess.ShouldBeTrue();
        product.Activate(hasActiveVariant: true, Now).IsSuccess.ShouldBeTrue();
        product.IsActive.ShouldBeTrue();

        product.Deactivate(Now).ShouldBeTrue();
        product.Deactivate(Now).ShouldBeFalse();
    }

    [Fact]
    public void SetImages_KeepsOrder_AndDiffsChanges()
    {
        var product = New();
        Guid[] first = [Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()];

        product.SetImages(first).IsSuccess.ShouldBeTrue();
        product.Images.Select(i => i.ImageId).ShouldBe(first);
        product.Images.Select(i => i.SortOrder).ShouldBe([0, 1, 2]);
        product.Images.ShouldAllBe(i => i.ProductId == product.Id);

        var added = Guid.NewGuid();
        product.SetImages([first[2], added, first[0]]).IsSuccess.ShouldBeTrue();
        product.Images.Select(i => i.ImageId).ShouldBe([first[2], added, first[0]]);

        product.SetImages([]).IsSuccess.ShouldBeTrue();
        product.Images.ShouldBeEmpty();
    }

    [Fact]
    public void SetImages_RejectsMoreThanTenOrDuplicates()
    {
        var product = New();

        var tooMany = product.SetImages(Enumerable.Range(0, 11).Select(_ => Guid.NewGuid()).ToList());
        tooMany.IsFailure.ShouldBeTrue();
        tooMany.Error.FieldErrors!.Keys.ShouldBe(["imageIds"]);

        var id = Guid.NewGuid();
        product.SetImages([id, id]).Error.FieldErrors!.Keys.ShouldBe(["imageIds"]);

        product.SetImages(Enumerable.Range(0, 10).Select(_ => Guid.NewGuid()).ToList()).IsSuccess.ShouldBeTrue();
    }
}
