using Zebda.Domain.Catalog;
using Zebda.Domain.Common;
using static Zebda.Domain.Tests.Catalog.CatalogTestData;

namespace Zebda.Domain.Tests.Catalog;

public class CategoryTests
{
    [Fact]
    public void Create_IsActive_WithNormalisedNameAndSlug()
    {
        var parent = Guid.NewGuid();
        var category = Category.Create("  ألبان   وبيض ", "  dairy-eggs ", parent, null, 3, Now);

        category.Name.ShouldBe("ألبان وبيض");
        category.Slug.ShouldBe("dairy-eggs");
        category.ParentId.ShouldBe(parent);
        category.SortOrder.ShouldBe(3);
        category.IsActive.ShouldBeTrue();
        category.CreatedAt.ShouldBe(Now);
        category.ShouldBeAssignableTo<IAuditable>();
        Category.Create("لبن", "   ", null, null, 0, Now).Slug.ShouldBeNull();
    }

    [Fact]
    public void Update_Move_Reorder_AndActivation()
    {
        var category = Category.Create("لبن", null, null, null, 0, Now);
        var image = Guid.NewGuid();
        var later = Now.AddHours(1);

        category.Update(" لبن  رائب ", "milk", image, later);
        category.Name.ShouldBe("لبن رائب");
        category.ImageId.ShouldBe(image);
        category.UpdatedAt.ShouldBe(later);

        var parent = Guid.NewGuid();
        category.MoveTo(parent, 4, later);
        category.ParentId.ShouldBe(parent);
        category.SortOrder.ShouldBe(4);

        category.SetSortOrder(4, later.AddHours(1));
        category.UpdatedAt.ShouldBe(later);
        category.SetSortOrder(1, later.AddHours(1));
        category.SortOrder.ShouldBe(1);
        Should.Throw<ArgumentOutOfRangeException>(() => category.SetSortOrder(-1, later));

        category.Activate(later).ShouldBeFalse();
        category.Deactivate(later).ShouldBeTrue();
        category.Deactivate(later).ShouldBeFalse();
        category.IsActive.ShouldBeFalse();
        category.Activate(later).ShouldBeTrue();
    }

    [Theory]
    [InlineData("dairy-eggs", true)]
    [InlineData("a1", true)]
    [InlineData("Dairy Eggs", false)]
    [InlineData("dairy--eggs", false)]
    [InlineData("-dairy", false)]
    [InlineData("a", false)]
    [InlineData(null, false)]
    public void IsValidSlug(string? slug, bool valid) => Category.IsValidSlug(slug).ShouldBe(valid);

    [Fact]
    public void IsValidSlug_RejectsOver60Characters()
    {
        Category.IsValidSlug(new string('a', 60)).ShouldBeTrue();
        Category.IsValidSlug(new string('a', 61)).ShouldBeFalse();
    }

    [Fact]
    public void NameKey_IsCaseInsensitiveAndTrimmed()
    {
        Category.NameKey("  Dairy  Eggs ").ShouldBe(Category.NameKey("dairy eggs"));
        Category.NormalizeName(null).ShouldBe(string.Empty);
    }
}
