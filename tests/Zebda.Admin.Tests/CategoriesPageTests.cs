using Bunit;
using MudBlazor;
using NSubstitute;
using Zebda.Admin.Components.Dialogs;
using Zebda.Admin.Components.Pages;
using Zebda.Admin.Components.Shared;
using Zebda.ApiClient;

namespace Zebda.Admin.Tests;

/// <summary>AC 25: A04 categories — indented tree, reorder, valid parents, deactivation warning.</summary>
public sealed class CategoriesPageTests : ComponentTestBase
{
    private readonly AdminCategoryResponse _dairy;
    private readonly AdminCategoryResponse _milk;
    private readonly AdminCategoryResponse _cheese;
    private readonly AdminCategoryResponse _white;
    private readonly AdminCategoryResponse _bakery;

    public CategoriesPageTests()
    {
        _dairy = CatalogFakes.Category("ألبان", sortOrder: 0, productCount: 1);
        _milk = CatalogFakes.Category("لبن", _dairy.Id, depth: 2, sortOrder: 0, productCount: 4);
        _cheese = CatalogFakes.Category("جبن", _dairy.Id, depth: 2, sortOrder: 1, productCount: 2);
        _white = CatalogFakes.Category("جبن أبيض", _cheese.Id, depth: 3, sortOrder: 0, productCount: 3);
        _bakery = CatalogFakes.Category("مخبوزات", sortOrder: 1);
        _dairy.ImageUrl = "/api/v1/images/dairy/thumb";
        Api.AdminListCategoriesAsync(Arg.Any<CancellationToken>()).Returns([_dairy, _milk, _cheese, _white, _bakery]);
    }

    private IRenderedComponent<ProvidersHost> RenderPage(params string[] permissions)
    {
        SignInWith(permissions);
        var host = RenderWithProviders<Categories>();
        host.WaitForAssertion(() => host.FindAll(".category-row").Count.ShouldBe(5));
        return host;
    }

    private AngleSharp.Dom.IElement RowOf(IRenderedComponent<ProvidersHost> host, AdminCategoryResponse category) =>
        host.FindAll(".category-row").Single(r => r.GetAttribute("data-id") == category.Id.ToString());

    [Fact]
    public void RendersTheIndentedTree_InOrder()
    {
        var host = RenderPage(AdminPermissions.CatalogRead);

        var rows = host.FindAll(".category-row");
        rows.Select(r => r.GetAttribute("data-id")).ShouldBe(new[] { _dairy, _milk, _cheese, _white, _bakery }.Select(c => c.Id.ToString()));
        rows[1].ClassList.ShouldContain("category-depth-2");
        rows[3].ClassList.ShouldContain("category-depth-3");
        host.Find("img.category-thumbnail").GetAttribute("src").ShouldBe(PublicApi + "/api/v1/images/dairy/thumb");
        host.FindAll(".move-up").ShouldBeEmpty();
        host.FindAll(".create-root").ShouldBeEmpty();
    }

    [Fact]
    public void MoveDown_ReordersTheSiblings()
    {
        var host = RenderPage(AdminPermissions.CatalogRead, AdminPermissions.CatalogWrite);
        RowOf(host, _white).QuerySelectorAll(".add-child").ShouldBeEmpty();

        RowOf(host, _milk).QuerySelector(".move-down")!.Click();

        host.WaitForAssertion(() => Api.Received(1).AdminReorderCategoriesAsync(
            Arg.Is<ReorderCategoriesRequest>(r => r.ParentId == _dairy.Id && r.CategoryIds.SequenceEqual(new[] { _cheese.Id, _milk.Id })),
            Arg.Any<CancellationToken>()));
    }

    [Fact]
    public void MoveUp_OfTheSecondRoot_SwapsTheRoots()
    {
        var host = RenderPage(AdminPermissions.CatalogRead, AdminPermissions.CatalogWrite);

        RowOf(host, _bakery).QuerySelector(".move-up")!.Click();

        host.WaitForAssertion(() => Api.Received(1).AdminReorderCategoriesAsync(
            Arg.Is<ReorderCategoriesRequest>(r => r.ParentId == null && r.CategoryIds.SequenceEqual(new[] { _bakery.Id, _dairy.Id })),
            Arg.Any<CancellationToken>()));
    }

    [Fact]
    public void Deactivate_WarnsWithTheSubtreeProductCount()
    {
        var host = RenderPage(AdminPermissions.CatalogRead, AdminPermissions.CatalogWrite);

        RowOf(host, _cheese).QuerySelector(".deactivate-category")!.Click();

        host.WaitForAssertion(() => TextOf(host).ShouldContain("لن يرى العملاء 5 منتج فيها"));
        host.FindAll(".mud-dialog button").Single(b => b.TextContent.Trim() == "إيقاف").Click();
        host.WaitForAssertion(() => Api.Received(1).AdminDeactivateCategoryAsync(_cheese.Id, Arg.Any<CancellationToken>()));
    }

    [Fact]
    public void ParentSelect_OffersOnlyValidParents()
    {
        var all = new[] { _dairy, _milk, _cheese, _white, _bakery };

        CategoryTreeView.ValidParents(all, _cheese.Id).Select(c => c.Id).ShouldBe([_dairy.Id, _bakery.Id], ignoreOrder: true);
        CategoryTreeView.ValidParents(all, _milk.Id).Select(c => c.Id).ShouldBe([_dairy.Id, _cheese.Id, _bakery.Id], ignoreOrder: true);
        CategoryTreeView.ValidParents(all, null).Select(c => c.Id).ShouldBe([_dairy.Id, _milk.Id, _cheese.Id, _bakery.Id], ignoreOrder: true);
        CategoryTreeView.SubtreeProductCount(all, _dairy.Id).ShouldBe(10);
        CategoryTreeView.Indented(_white).ShouldBe("— — جبن أبيض");
    }

    [Fact]
    public void CategoryDialog_ParentSelect_ListsOnlyValidParents()
    {
        Api.AdminGetCategoryAsync(_cheese.Id, Arg.Any<CancellationToken>()).Returns(FakeApi.Versioned(_cheese, "\"9\""));
        var host = RenderWithProviders<DialogOpener>();
        var dialogs = (IDialogService)Services.GetService(typeof(IDialogService))!;
        var parameters = new DialogParameters<CategoryDialog> { { d => d.Categories, new[] { _dairy, _milk, _cheese, _white, _bakery } }, { d => d.Id, _cheese.Id } };
        host.InvokeAsync(() => dialogs.ShowAsync<CategoryDialog>("تعديل قسم", parameters));
        host.WaitForAssertion(() => host.FindAll(".category-dialog .field-parent").Count.ShouldBe(1));

        var dialog = host.FindComponent<CategoryDialog>().Instance;

        dialog.ValidParents.Select(c => c.Id).ShouldBe([_dairy.Id, _bakery.Id], ignoreOrder: true);
    }

    private sealed class DialogOpener : Microsoft.AspNetCore.Components.ComponentBase;
}
