using Bunit;
using MudBlazor;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Zebda.Admin.Components.Dialogs;
using Zebda.ApiClient;

namespace Zebda.Admin.Tests;

/// <summary>AC 25: price and stock dialogs.</summary>
public sealed class CatalogDialogTests : ComponentTestBase
{
    private IRenderedComponent<ProvidersHost> Open<TDialog>(DialogParameters<TDialog> parameters, string selector)
        where TDialog : Microsoft.AspNetCore.Components.IComponent
    {
        var host = RenderWithProviders<DialogOpener>();
        var dialogs = (IDialogService)Services.GetService(typeof(IDialogService))!;
        host.InvokeAsync(() => dialogs.ShowAsync<TDialog>("حوار", parameters));
        host.WaitForAssertion(() => host.FindAll(selector).Count.ShouldBe(1));
        return host;
    }

    private IRenderedComponent<ProvidersHost> OpenPrice(AdminVariantResponse variant) =>
        Open(new DialogParameters<VariantPriceDialog> { { d => d.VariantId, variant.Id } }, ".variant-price-dialog .field-price input");

    [Fact]
    public void PriceDialog_SendsPiastres_AndUtcSaleDates_WithIfMatch()
    {
        var variant = CatalogFakes.Variant();
        Api.AdminGetVariantAsync(variant.Id, Arg.Any<CancellationToken>()).Returns(FakeApi.Versioned(variant, "\"3\""));
        Api.AdminSetVariantPriceAsync(variant.Id, Arg.Any<string>(), Arg.Any<SetVariantPriceRequest>(), Arg.Any<CancellationToken>())
            .Returns(FakeApi.Versioned(variant, "\"4\""));
        var host = OpenPrice(variant);

        host.Find(".field-price input").Change("45.5");
        host.Find(".field-sale-price input").Change("39.75");
        host.Find(".field-sale-starts input").Change("2026-12-20T10:00");
        host.Find(".field-sale-ends input").Change("2026-12-25T23:30");
        host.Find(".save-price").Click();

        host.WaitForAssertion(() => Api.Received(1).AdminSetVariantPriceAsync(
            variant.Id,
            "\"3\"",
            Arg.Is<SetVariantPriceRequest>(r => r.Price == 4550 && r.SalePrice == 3975
                && r.SaleStartsAt == new DateTimeOffset(2026, 12, 20, 8, 0, 0, TimeSpan.Zero)
                && r.SaleEndsAt == new DateTimeOffset(2026, 12, 25, 21, 30, 0, TimeSpan.Zero)),
            Arg.Any<CancellationToken>()));
    }

    [Theory]
    [InlineData("45.555")]
    [InlineData("0")]
    public void PriceDialog_RejectsInvalidAmounts_WithoutCallingTheApi(string price)
    {
        var variant = CatalogFakes.Variant();
        Api.AdminGetVariantAsync(variant.Id, Arg.Any<CancellationToken>()).Returns(FakeApi.Versioned(variant, "\"3\""));
        var host = OpenPrice(variant);

        host.Find(".field-price input").Change(price);
        host.Find(".save-price").Click();

        host.WaitForAssertion(() => TextOf(host).ShouldContain("أدخل مبلغاً أكبر من صفر بحد أقصى رقمين عشريين"));
        Api.DidNotReceive().AdminSetVariantPriceAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<SetVariantPriceRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public void PriceDialog_PreconditionFailed_ShowsTheMessage_AndReloads()
    {
        var variant = CatalogFakes.Variant();
        Api.AdminGetVariantAsync(variant.Id, Arg.Any<CancellationToken>()).Returns(FakeApi.Versioned(variant, "\"3\""));
        Api.AdminSetVariantPriceAsync(variant.Id, Arg.Any<string>(), Arg.Any<SetVariantPriceRequest>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(FakeApi.Problem(412, "common.precondition_failed", "تم تعديل البيانات من مستخدم آخر، أعد التحميل وحاول مرة أخرى"));
        var host = OpenPrice(variant);

        host.Find(".save-price").Click();

        host.WaitForAssertion(() => TextOf(host).ShouldContain("تم تعديل البيانات من مستخدم آخر"));
        host.WaitForAssertion(() => Api.Received(2).AdminGetVariantAsync(variant.Id, Arg.Any<CancellationToken>()));
    }

    [Fact]
    public void StockDialog_AfterNoAnswer_LocksTheFields_AndRepeatsWithTheSameKey()
    {
        var variant = CatalogFakes.Variant(stock: 7);
        var keys = new List<Guid>();
        Api.AdminAdjustStockAsync(variant.Id, Arg.Do<Guid>(keys.Add), Arg.Any<StockAdjustmentRequest>(), Arg.Any<CancellationToken>())
            .Returns(
                _ => throw new HttpRequestException("connection reset"),
                _ => Task.FromResult(new StockAdjustmentResponse { VariantId = variant.Id, StockQty = 31, Movement = new StockMovementResponse() }));
        var host = Open(new DialogParameters<StockAdjustmentDialog> { { d => d.Variant, variant } }, ".stock-adjustment-dialog .field-delta input");

        host.Find(".field-delta input").Change("24");
        host.Find(".save-adjustment").Click();
        host.WaitForAssertion(() => host.FindAll(".retry-adjustment").Count.ShouldBe(1));
        host.FindAll(".save-adjustment").ShouldBeEmpty();
        host.FindAll(".result-unknown").Count.ShouldBe(1);
        host.Find(".field-delta input").HasAttribute("readonly").ShouldBeTrue();
        host.Find(".field-note input").HasAttribute("readonly").ShouldBeTrue();
        host.FindComponent<MudSelect<StockMovementReason>>().Instance.ReadOnly.ShouldBeTrue();
        host.Find(".retry-adjustment").Click();

        host.WaitForAssertion(() => keys.Count.ShouldBe(2));
        keys.Distinct().Count().ShouldBe(1);
        keys[0].ShouldNotBe(Guid.Empty);
        Api.Received(2).AdminAdjustStockAsync(variant.Id, keys[0], Arg.Is<StockAdjustmentRequest>(r => r.Delta == 24 && r.Reason == StockMovementReason.Restock), Arg.Any<CancellationToken>());
    }

    /// <summary>P5 A4b rule 7: the answer is stored for the key, so the corrected request needs another one.</summary>
    [Theory]
    [InlineData(409, "catalog.stock_negative", null)]
    [InlineData(400, "common.validation_failed", "{\"delta\":[\"الكمية غير صحيحة\"]}")]
    public void StockDialog_AfterADefiniteAnswer_TheCorrectedRequestHasANewKey(int status, string code, string? errors)
    {
        var variant = CatalogFakes.Variant(stock: 7);
        var sent = new List<(Guid Key, int Delta)>();
        Api.AdminAdjustStockAsync(variant.Id, Arg.Any<Guid>(), Arg.Any<StockAdjustmentRequest>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            sent.Add((call.ArgAt<Guid>(1), call.Arg<StockAdjustmentRequest>().Delta));
            return sent.Count == 1
                ? throw FakeApi.Problem(status, code, "عنوان", errors)
                : Task.FromResult(new StockAdjustmentResponse { VariantId = variant.Id, StockQty = 0, Movement = new StockMovementResponse() });
        });
        var host = Open(new DialogParameters<StockAdjustmentDialog> { { d => d.Variant, variant } }, ".stock-adjustment-dialog .field-delta input");
        host.Find(".field-delta input").Change("-8");
        host.Find(".save-adjustment").Click();
        host.WaitForAssertion(() => TextOf(host).ShouldContain(errors is null ? "عنوان" : "الكمية غير صحيحة"));
        host.FindAll(".retry-adjustment").ShouldBeEmpty();

        host.Find(".field-delta input").Change("-7");
        host.Find(".save-adjustment").Click();

        host.WaitForAssertion(() => sent.Select(s => s.Delta).ShouldBe([-8, -7]));
        sent[0].Key.ShouldNotBe(sent[1].Key);
    }

    /// <summary>Closed, not cancelled: the product page reloads the stock.</summary>
    [Fact]
    public async Task StockDialog_ClosedAfterAnUnknownResult_IsNotACancel()
    {
        var variant = CatalogFakes.Variant(stock: 7);
        Api.AdminAdjustStockAsync(variant.Id, Arg.Any<Guid>(), Arg.Any<StockAdjustmentRequest>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(FakeApi.Problem(500, "common.unexpected", "عنوان"));
        var host = RenderWithProviders<DialogOpener>();
        var dialogs = (IDialogService)Services.GetService(typeof(IDialogService))!;
        var dialog = await host.InvokeAsync(() => dialogs.ShowAsync<StockAdjustmentDialog>("حوار", new DialogParameters<StockAdjustmentDialog> { { d => d.Variant, variant } }));
        host.WaitForAssertion(() => host.FindAll(".field-delta input").Count.ShouldBe(1));
        host.Find(".field-delta input").Change("5");
        host.Find(".save-adjustment").Click();
        host.WaitForAssertion(() => host.FindAll(".close-unknown").Count.ShouldBe(1));

        host.Find(".close-unknown").Click();

        (await dialog.Result)!.Canceled.ShouldBeFalse();
    }

    /// <summary>P5 A5: a field the dialog does not have must not swallow the error.</summary>
    [Fact]
    public void StockDialog_ErrorOnAnUnknownField_ShowsTheApiTitle()
    {
        var variant = CatalogFakes.Variant(stock: 7);
        Api.AdminAdjustStockAsync(variant.Id, Arg.Any<Guid>(), Arg.Any<StockAdjustmentRequest>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(FakeApi.Problem(400, "common.validation_failed", "البيانات المُرسلة غير صحيحة", "{\"other\":[\"x\"]}"));
        var host = Open(new DialogParameters<StockAdjustmentDialog> { { d => d.Variant, variant } }, ".stock-adjustment-dialog .field-delta input");

        host.Find(".field-delta input").Change("5");
        host.Find(".save-adjustment").Click();

        host.WaitForAssertion(() => System.Net.WebUtility.HtmlDecode(host.Find(".adjustment-error").TextContent).ShouldContain("البيانات المُرسلة غير صحيحة"));
    }

    [Fact]
    public void StockDialog_RequiresANoteForOther_AndShowsTheNegativeStockTitle()
    {
        var variant = CatalogFakes.Variant(stock: 3);
        Api.AdminAdjustStockAsync(variant.Id, Arg.Any<Guid>(), Arg.Any<StockAdjustmentRequest>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(FakeApi.Problem(409, "catalog.stock_negative", "الكمية في المخزون لا تكفي لهذا التعديل"));
        var host = Open(new DialogParameters<StockAdjustmentDialog> { { d => d.Variant, variant } }, ".stock-adjustment-dialog .field-delta input");

        host.Find(".field-delta input").Change("-10");
        host.FindComponent<MudSelect<StockMovementReason>>().InvokeAsync(() => host.FindComponent<MudSelect<StockMovementReason>>().Instance.SelectOption(StockMovementReason.Other));
        host.Find(".save-adjustment").Click();

        host.WaitForAssertion(() => TextOf(host).ShouldContain(StockAdjustmentDialog.NoteRequired));
        Api.DidNotReceive().AdminAdjustStockAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<StockAdjustmentRequest>(), Arg.Any<CancellationToken>());

        host.Find(".field-note input").Change("جرد");
        host.Find(".save-adjustment").Click();

        host.WaitForAssertion(() => System.Net.WebUtility.HtmlDecode(host.Find(".adjustment-error").TextContent).ShouldContain("الكمية في المخزون لا تكفي لهذا التعديل"));
        Api.Received(1).AdminAdjustStockAsync(variant.Id, Arg.Any<Guid>(), Arg.Is<StockAdjustmentRequest>(r => r.Delta == -10 && r.Reason == StockMovementReason.Other && r.Note == "جرد"), Arg.Any<CancellationToken>());
    }

    private sealed class DialogOpener : Microsoft.AspNetCore.Components.ComponentBase;
}
