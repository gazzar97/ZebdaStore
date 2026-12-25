using Bunit;
using MudBlazor;
using MudBlazor.Extensions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Zebda.Admin.Components.Pages;
using Zebda.Admin.Components.Shared;
using Zebda.ApiClient;

namespace Zebda.Admin.Tests;

/// <summary>AC 25: A03 product editor — permission-gated controls, 412 reload.</summary>
public sealed class ProductEditorTests : ComponentTestBase
{
    private AdminProductResponse GivenProduct()
    {
        var product = CatalogFakes.Product(CatalogFakes.Variant());
        Api.AdminListCategoriesAsync(Arg.Any<CancellationToken>()).Returns([CatalogFakes.Category("ألبان")]);
        Api.AdminGetProductAsync(product.Id, Arg.Any<CancellationToken>()).Returns(FakeApi.Versioned(product, "\"42\""));
        return product;
    }

    private IRenderedComponent<ProvidersHost> RenderEditor(Guid id)
    {
        var host = Render<ProvidersHost>(p => p.AddChildContent<ProductEditor>(e => e.Add(x => x.Id, id)));

        // The fake answers at once, so the page is complete when Render returns; a wait would only add bUnit's limit of one second.
        host.FindAll(".variant-name").Count.ShouldBe(1);
        return host;
    }

    [Fact]
    public void ReadOnlyAdmin_SeesNoEditControls()
    {
        SignInWith(AdminPermissions.CatalogRead);
        var host = RenderEditor(GivenProduct().Id);

        host.FindAll(".save-product").ShouldBeEmpty();
        host.FindAll(".product-active-switch").ShouldBeEmpty();
        host.FindAll(".add-variant").ShouldBeEmpty();
        host.FindAll(".edit-variant").ShouldBeEmpty();
        host.FindAll(".edit-price").ShouldBeEmpty();
        host.FindAll(".adjust-stock").ShouldBeEmpty();
        host.FindAll(".upload-button").ShouldBeEmpty();
        host.FindAll(".stock-movements").Count.ShouldBe(1);
    }

    [Fact]
    public void WriteWithoutPricing_HidesPriceAndAddVariant()
    {
        SignInWith(AdminPermissions.CatalogRead, AdminPermissions.CatalogWrite);
        var host = RenderEditor(GivenProduct().Id);

        host.FindAll(".save-product").Count.ShouldBe(1);
        host.FindAll(".edit-variant").Count.ShouldBe(1);
        host.FindAll(".edit-price").ShouldBeEmpty();
        host.FindAll(".add-variant").ShouldBeEmpty();
        host.FindAll(".adjust-stock").ShouldBeEmpty();
    }

    [Fact]
    public void PricingOnly_ShowsPrice_ButNotAddVariant()
    {
        SignInWith(AdminPermissions.CatalogRead, AdminPermissions.CatalogPricing);
        var host = RenderEditor(GivenProduct().Id);

        host.FindAll(".edit-price").Count.ShouldBe(1);
        host.FindAll(".add-variant").ShouldBeEmpty();
        host.FindAll(".save-product").ShouldBeEmpty();
    }

    /// <summary>P5 A4b rule 7: neither Escape nor a click outside can leave an unknown result behind without a reload.</summary>
    [Fact]
    public void StockDialog_ClosesOnlyWithItsButtons_AndAnUnknownResultReloadsTheProduct()
    {
        SignInWith(AdminPermissions.CatalogRead, AdminPermissions.CatalogStock);
        var product = GivenProduct();
        Api.AdminAdjustStockAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<StockAdjustmentRequest>(), Arg.Any<CancellationToken>()).ThrowsAsync(new HttpRequestException());
        var host = RenderEditor(product.Id);
        host.Find(".adjust-stock").Click();
        host.WaitForElement(".field-delta input").Change("5");
        var options = host.FindComponent<MudDialogContainer>().Instance.GetState(c => c.Options);
        (options.BackdropClick, options.CloseOnEscapeKey).ShouldBe((false, false));

        host.Find(".save-adjustment").Click();
        host.WaitForElement(".close-unknown").Click();

        host.WaitForAssertion(() => Api.Received(2).AdminGetProductAsync(product.Id, Arg.Any<CancellationToken>()));
    }

    /// <summary>
    /// P5 A5: after a refused request the stock on the page may be old; without a request nothing is loaded. Every action is awaited, so
    /// no check has to be ready within the second that bUnit waits. The click that opens the dialog ends when the dialog is closed and
    /// the product is loaded again: awaiting it at once would never return.
    /// </summary>
    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 1)]
    public async Task StockDialog_Cancel_ReloadsTheProduct_OnlyAfterARequest(bool refused, int loads)
    {
        SignInWith(AdminPermissions.CatalogRead, AdminPermissions.CatalogStock);
        var product = GivenProduct();
        Api.AdminAdjustStockAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<StockAdjustmentRequest>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(FakeApi.Problem(409, "catalog.stock_negative", "الكمية في المخزون لا تكفي لهذا التعديل"));
        var host = RenderEditor(product.Id);
        var dialog = host.Find(".adjust-stock").ClickAsync();
        await host.InvokeAsync(() => { });
        await host.Find(".field-delta input").ChangeAsync(refused ? "-50" : "0");
        await host.Find(".save-adjustment").ClickAsync();
        TextOf(host).ShouldContain(refused ? "الكمية في المخزون لا تكفي" : "أدخل كمية لا تساوي صفراً");
        dialog.IsCompleted.ShouldBeFalse();

        await host.Find(".cancel-adjustment").ClickAsync();
        await dialog.WaitAsync(TimeSpan.FromSeconds(30), Xunit.TestContext.Current.CancellationToken);

        host.FindAll(".stock-adjustment-dialog").ShouldBeEmpty();
        await Api.Received(loads).AdminGetProductAsync(product.Id, Arg.Any<CancellationToken>());
    }

    [Fact]
    public void StockOnly_ShowsTheStockAction()
    {
        SignInWith(AdminPermissions.CatalogRead, AdminPermissions.CatalogStock);
        var host = RenderEditor(GivenProduct().Id);

        host.FindAll(".adjust-stock").Count.ShouldBe(1);
        host.FindAll(".edit-price").ShouldBeEmpty();
    }

    [Fact]
    public void WriteAndPricing_ShowAddVariant()
    {
        SignInWith(AdminPermissions.CatalogRead, AdminPermissions.CatalogWrite, AdminPermissions.CatalogPricing, AdminPermissions.CatalogStock);
        var host = RenderEditor(GivenProduct().Id);

        host.FindAll(".add-variant").Count.ShouldBe(1);
        host.FindAll(".edit-price").Count.ShouldBe(1);
        host.FindAll(".adjust-stock").Count.ShouldBe(1);
    }

    [Fact]
    public void Save_PreconditionFailed_ShowsTheMessage_AndReloads()
    {
        SignInWith(AdminPermissions.CatalogRead, AdminPermissions.CatalogWrite);
        var product = GivenProduct();
        Api.AdminUpdateProductAsync(product.Id, Arg.Any<string>(), Arg.Any<ProductRequest>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(FakeApi.Problem(412, "common.precondition_failed", "تم تعديل البيانات من مستخدم آخر، أعد التحميل وحاول مرة أخرى"));
        var host = RenderEditor(product.Id);

        host.Find(".field-name input").Change("جبنة رومي");
        host.Find(".save-product").Click();

        host.WaitForAssertion(() => TextOf(host).ShouldContain("تم تعديل البيانات من مستخدم آخر"));
        Api.Received(1).AdminUpdateProductAsync(product.Id, "\"42\"", Arg.Is<ProductRequest>(r => r.Name == "جبنة رومي"), Arg.Any<CancellationToken>());
        host.WaitForAssertion(() => Api.Received(2).AdminGetProductAsync(product.Id, Arg.Any<CancellationToken>()));
    }

    [Fact]
    public void UnknownProduct_ShowsAWarning()
    {
        SignInWith(AdminPermissions.CatalogRead);
        Api.AdminListCategoriesAsync(Arg.Any<CancellationToken>()).Returns([]);
        var id = Guid.NewGuid();
        Api.AdminGetProductAsync(id, Arg.Any<CancellationToken>()).ThrowsAsync(FakeApi.Problem(404, "common.not_found", "العنصر المطلوب غير موجود"));

        var host = Render<ProvidersHost>(p => p.AddChildContent<ProductEditor>(e => e.Add(x => x.Id, id)));

        host.WaitForAssertion(() => host.FindAll(".product-missing").Count.ShouldBe(1));
    }
}
