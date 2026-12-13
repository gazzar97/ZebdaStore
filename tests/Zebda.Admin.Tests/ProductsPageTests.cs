using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Zebda.Admin.Components.Pages;
using Zebda.Admin.Components.Shared;
using Zebda.ApiClient;

namespace Zebda.Admin.Tests;

/// <summary>AC 25: A02 products list — rows, URL filters, bulk activation summary.</summary>
public sealed class ProductsPageTests : ComponentTestBase
{
    private void GivenProducts(params AdminProductListItem[] rows)
    {
        Api.AdminListCategoriesAsync(Arg.Any<CancellationToken>()).Returns([CatalogFakes.Category("ألبان")]);
        Api.AdminListProductsAsync(Arg.Any<string?>(), Arg.Any<Guid?>(), Arg.Any<bool?>(), Arg.Any<bool?>(), Arg.Any<StockStatus?>(), Arg.Any<int?>(), Arg.Any<int?>(), Arg.Any<CancellationToken>())
            .Returns(CatalogFakes.Page(rows));
    }

    private NavigationManager Navigation => Services.GetRequiredService<NavigationManager>();

    [Fact]
    public void RendersRows_WithThumbnailsFromThePublicApi_AndMoney()
    {
        SignInWith(AdminPermissions.CatalogRead);
        var row = CatalogFakes.Row("جبنة بيضاء", active: true, thumb: "/api/v1/images/abc/thumb");
        GivenProducts(row, CatalogFakes.Row("لبن"));
        Navigation.NavigateTo("/products");

        var host = RenderWithProviders<Products>();

        host.WaitForAssertion(() => host.FindAll(".product-name").Count.ShouldBe(2));
        host.Find("img.product-thumbnail").GetAttribute("src").ShouldBe(PublicApi + "/api/v1/images/abc/thumb");
        var text = TextOf(host);
        text.ShouldContain("جبنة بيضاء");
        text.ShouldContain("45.00 ج.م – 1,250.00 ج.م");
        text.ShouldContain("مخزون منخفض");
        host.FindAll(".create-product").ShouldBeEmpty();
        host.FindAll(".bulk-activate").ShouldBeEmpty();
    }

    [Fact]
    public void UrlFilters_AreSentToTheApi_AndSearchingWritesTheUrl()
    {
        SignInWith(AdminPermissions.CatalogRead);
        GivenProducts();
        var categoryId = Guid.NewGuid();
        Navigation.NavigateTo($"/products?q=جبن&categoryId={categoryId}&isActive=false&onSale=true&stock=OutOfStock&page=2");

        var host = RenderWithProviders<Products>();

        host.WaitForAssertion(() => Api.Received().AdminListProductsAsync("جبن", categoryId, false, true, StockStatus.OutOfStock, 2, 20, Arg.Any<CancellationToken>()));

        host.Find(".search-box input").Change("زبادي");
        host.Find(".search-button").Click();

        host.WaitForAssertion(() =>
        {
            var uri = Uri.UnescapeDataString(Navigation.Uri);
            uri.ShouldContain("q=زبادي");
            uri.ShouldContain("stock=OutOfStock");
            uri.ShouldNotContain("page=");
        });
        host.WaitForAssertion(() => Api.Received().AdminListProductsAsync("زبادي", categoryId, false, true, StockStatus.OutOfStock, 1, 20, Arg.Any<CancellationToken>()));
    }

    [Fact]
    public void BulkActivate_ReportsSuccesses_AndTheFailingTitle()
    {
        SignInWith(AdminPermissions.CatalogRead, AdminPermissions.CatalogWrite);
        var rows = new[] { CatalogFakes.Row("جبنة"), CatalogFakes.Row("لبن"), CatalogFakes.Row("زبدة") };
        GivenProducts(rows);
        Api.AdminActivateProductAsync(rows[1].Id, Arg.Any<CancellationToken>())
            .ThrowsAsync(FakeApi.Problem(409, "catalog.product_not_activatable", "لا يمكن تفعيل المنتج قبل إضافة عبوة مفعّلة"));
        Navigation.NavigateTo("/products");
        var host = RenderWithProviders<Products>();
        host.WaitForAssertion(() => host.FindAll(".row-select input").Count.ShouldBe(3));

        foreach (var index in new[] { 0, 1, 2 })
        {
            host.FindAll(".row-select input")[index].Change(true);
        }

        host.Find(".bulk-activate").Click();

        host.WaitForAssertion(() =>
        {
            var summary = System.Net.WebUtility.HtmlDecode(host.Find(".bulk-summary").TextContent);
            summary.ShouldContain("تم تفعيل 2 من 3");
            summary.ShouldContain("لبن: لا يمكن تفعيل المنتج قبل إضافة عبوة مفعّلة");
        });
        foreach (var row in rows)
        {
            Api.Received(1).AdminActivateProductAsync(row.Id, Arg.Any<CancellationToken>());
        }
    }
}
