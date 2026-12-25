using System.Net;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using MudBlazor;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Zebda.Admin.Components.Dialogs;
using Zebda.Admin.Components.Layout;
using Zebda.Admin.Components.Pages;
using Zebda.Admin.Components.Shared;
using Zebda.ApiClient;
using OrderDetailsPage = Zebda.Admin.Components.Pages.OrderDetails;

namespace Zebda.Admin.Tests;

internal static class OrderFakes
{
    public static AdminOrderListItem ListItem(OrderStatus status = OrderStatus.Pending, DateTimeOffset? placedAt = null, string phone = "+20 10x xxx xx34", bool isGroup = false) => new()
    {
        Id = Guid.NewGuid(),
        OrderNumber = "ZB-260001",
        PlacedAt = placedAt ?? new DateTimeOffset(2026, 12, 15, 10, 0, 0, TimeSpan.Zero),
        Status = status,
        CustomerId = Guid.NewGuid(),
        CustomerName = "منى أحمد",
        CustomerPhone = phone,
        ItemCount = 3,
        Total = 27_500,
        IsGroup = isGroup,
    };

    public static PagedResponseOfAdminOrderListItem Page(params AdminOrderListItem[] items) =>
        new() { Items = items, Page = 1, PageSize = 20, TotalCount = items.Length };

    public static AdminOrderDetails Details(
        OrderStatus status = OrderStatus.Pending,
        string phone = "+201001234567",
        OrderStatus[]? next = null,
        bool canCancel = true,
        bool canReturn = false) => new()
        {
            Id = Guid.NewGuid(),
            OrderNumber = "ZB-260042",
            Status = status,
            PlacedAt = new DateTimeOffset(2026, 12, 15, 10, 0, 0, TimeSpan.Zero),
            Customer = new AdminOrderCustomer { Id = Guid.NewGuid(), Name = "منى أحمد", Phone = phone },
            DeliveryAddress = new AdminOrderAddress { Label = "البيت", Governorate = "القاهرة", CityArea = "مدينة نصر", Street = "شارع عباس العقاد", Building = "12", Landmark = "بجوار المسجد" },
            Notes = "الدور التالت",
            Items =
            [
                new AdminOrderItem
                {
                    VariantId = Guid.NewGuid(),
                    ProductId = Guid.NewGuid(),
                    ProductName = "لبن كامل الدسم",
                    VariantName = "١ لتر",
                    Sku = "MILK-1L",
                    Quantity = 3,
                    UnitPrice = 10_000,
                    UnitSalePrice = 9_000,
                    LineSubtotal = 27_000,
                    LineDiscount = 2_000,
                },
            ],
            Discounts = [new AdminOrderDiscount { Source = OrderDiscountSource.PromoCode, Label = "كود الخصم ZEBDA10", Amount = 2_000 }],
            Subtotal = 27_000,
            DiscountTotal = 2_000,
            DeliveryFee = 2_500,
            Total = 27_500,
            PromoCode = "ZEBDA10",
            History =
            [
                new AdminOrderHistoryEntry { ToStatus = OrderStatus.Pending, ActorType = OrderActorType.Customer, At = new DateTimeOffset(2026, 12, 15, 10, 0, 0, TimeSpan.Zero) },
                new AdminOrderHistoryEntry { FromStatus = OrderStatus.Pending, ToStatus = OrderStatus.Confirmed, ActorType = OrderActorType.Admin, ActorName = "مسؤول الطلبات", Reason = "اتصلنا بالعميل", At = new DateTimeOffset(2026, 12, 15, 10, 5, 0, TimeSpan.Zero) },
            ],
            NextStatuses = next ?? [OrderStatus.Confirmed],
            CanCancel = canCancel,
            CanReturn = canReturn,
        };
}

/// <summary>P4 AC 15 (A05): filters in the URL, Cairo days sent as UTC, chips, masked phones, auto-refresh and the new-order tone.</summary>
public sealed class OrdersPageTests : ComponentTestBase
{
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 15, 12, 0, 0, TimeSpan.Zero));

    public OrdersPageTests()
    {
        Services.AddSingleton<TimeProvider>(_time);
        SignInWith(AdminPermissions.OrdersRead);
    }

    private NavigationManager Navigation => Services.GetRequiredService<NavigationManager>();

    private void GivenOrders(params PagedResponseOfAdminOrderListItem[] pages)
    {
        var call = Api.AdminListOrdersAsync(
            Arg.Any<IEnumerable<OrderStatus>?>(), Arg.Any<DateTimeOffset?>(), Arg.Any<DateTimeOffset?>(), Arg.Any<string?>(), Arg.Any<bool?>(),
            Arg.Any<Guid?>(), Arg.Any<int?>(), Arg.Any<int?>(), Arg.Any<CancellationToken>());
        call.Returns(pages[0], pages.Skip(1).ToArray());
    }

    [Fact]
    public void UrlFilters_AreSent_WithCairoDaysAsAUtcHalfOpenRange()
    {
        GivenOrders(OrderFakes.Page());
        Navigation.NavigateTo("/orders?status=Pending&status=confirmed&status=Bogus&from=2026-12-10&to=2026-12-11&q=%20ZB-26%20&isGroup=true&page=2");

        RenderWithProviders<Orders>();

        Api.Received().AdminListOrdersAsync(
            Arg.Is<IEnumerable<OrderStatus>?>(s => s != null && s.SequenceEqual(new[] { OrderStatus.Pending, OrderStatus.Confirmed })),
            new DateTimeOffset(2026, 12, 9, 22, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 12, 11, 22, 0, 0, TimeSpan.Zero),
            "ZB-26",
            true,
            null,
            2,
            Orders.PageSize,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public void NoFilters_SendsNulls_AndShowsTheEmptyState()
    {
        GivenOrders(OrderFakes.Page());
        Navigation.NavigateTo("/orders");

        var host = RenderWithProviders<Orders>();

        Api.Received().AdminListOrdersAsync(null, null, null, null, null, null, 1, Orders.PageSize, Arg.Any<CancellationToken>());
        TextOf(host).ShouldContain("لا توجد طلبات");
    }

    [Fact]
    public void Rows_ShowTheStatusChip_GroupBadge_MaskedPhone_AndCollectAmount()
    {
        GivenOrders(OrderFakes.Page(OrderFakes.ListItem(OrderStatus.OutForDelivery, isGroup: true)));
        Navigation.NavigateTo("/orders");

        var host = RenderWithProviders<Orders>();

        host.WaitForAssertion(() => host.FindAll(".order-link").Count.ShouldBe(1));
        var text = TextOf(host);
        text.ShouldContain("ZB-260001");
        text.ShouldContain("منى أحمد");
        text.ShouldContain(OrderLabels.Status(OrderStatus.OutForDelivery));
        text.ShouldContain(OrderLabels.GroupBadge);
        WebUtility.HtmlDecode(host.Find(".order-phone").TextContent).ShouldBe("+20 10x xxx xx34");
        host.Find(".order-link").GetAttribute("href").ShouldStartWith("/orders/");
        host.FindComponent<OrderStatusChip>().Instance.Status.ShouldBe(OrderStatus.OutForDelivery);
    }

    [Fact]
    public async Task ApplyFilters_WritesTheSelectionToTheUrl()
    {
        GivenOrders(OrderFakes.Page());
        Navigation.NavigateTo("/orders?page=3");
        var host = RenderWithProviders<Orders>();

        await host.Find(".status-filter-Pending").ClickAsync();
        await host.Find(".filter-q input").ChangeAsync("  منى ");
        await host.Find(".apply-filters").ClickAsync();

        var uri = Uri.UnescapeDataString(Navigation.Uri);
        uri.ShouldContain("status=Pending");
        uri.ShouldContain("q=منى");
        uri.ShouldNotContain("page=");
    }

    [Fact]
    public async Task ClickingARow_OpensTheOrder()
    {
        var item = OrderFakes.ListItem();
        GivenOrders(OrderFakes.Page(item));
        Navigation.NavigateTo("/orders");
        var host = RenderWithProviders<Orders>();
        host.WaitForAssertion(() => host.FindAll("tr.order-row").Count.ShouldBe(1));

        await host.Find("tr.order-row").ClickAsync();

        Navigation.Uri.ShouldEndWith($"/orders/{item.Id}");
    }

    [Fact]
    public async Task Timer_RefreshesEvery30Seconds_UntilThePageIsDisposed()
    {
        GivenOrders(OrderFakes.Page());
        Navigation.NavigateTo("/orders");
        var host = RenderWithProviders<Orders>();
        Api.ReceivedCalls().Count(c => c.GetMethodInfo().Name == nameof(IZebdaApiClient.AdminListOrdersAsync)).ShouldBe(1);

        _time.Advance(Orders.RefreshInterval - TimeSpan.FromSeconds(1));
        CallsShouldStay(1);
        _time.Advance(TimeSpan.FromSeconds(1));
        host.WaitForAssertion(() => ListCalls().ShouldBe(2));
        _time.Advance(Orders.RefreshInterval);
        host.WaitForAssertion(() => ListCalls().ShouldBe(3));

        await DisposeComponentsAsync();
        _time.Advance(Orders.RefreshInterval * 3);
        CallsShouldStay(3);
    }

    [Fact]
    public async Task Refresh_UsesTheAppliedUrlFilters_NotUnappliedSelections()
    {
        GivenOrders(OrderFakes.Page());
        Navigation.NavigateTo("/orders?status=Confirmed&isGroup=false");
        var host = RenderWithProviders<Orders>();
        host.Find(".status-filter-Pending").Click();
        Api.ClearReceivedCalls();

        _time.Advance(Orders.RefreshInterval);

        host.WaitForAssertion(() => ListCalls().ShouldBe(1));
        await Api.Received(1).AdminListOrdersAsync(
            Arg.Is<IEnumerable<OrderStatus>?>(s => s != null && s.SequenceEqual(new[] { OrderStatus.Confirmed })),
            null,
            null,
            null,
            false,
            null,
            1,
            Orders.PageSize,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Refresh_BeepsOnlyForANewerPendingOrder_WhenTheToneIsOn()
    {
        var older = OrderFakes.ListItem(placedAt: new DateTimeOffset(2026, 12, 15, 10, 0, 0, TimeSpan.Zero));
        var newerConfirmed = OrderFakes.ListItem(OrderStatus.Confirmed, new DateTimeOffset(2026, 12, 15, 11, 0, 0, TimeSpan.Zero));
        var newerPending = OrderFakes.ListItem(placedAt: new DateTimeOffset(2026, 12, 15, 11, 30, 0, TimeSpan.Zero));
        GivenOrders(OrderFakes.Page(older), OrderFakes.Page(older), OrderFakes.Page(newerConfirmed, older), OrderFakes.Page(newerPending, newerConfirmed, older));
        JSInterop.Setup<bool>("zebdaOrderAlert.isEnabled").SetResult(true);
        JSInterop.SetupVoid("zebdaOrderAlert.beep").SetVoidResult();
        Navigation.NavigateTo("/orders");
        var host = RenderWithProviders<Orders>();
        var page = host.FindComponent<Orders>();
        host.WaitForAssertion(() => JSInterop.VerifyInvoke("zebdaOrderAlert.isEnabled"));

        await page.InvokeAsync(page.Instance.RefreshAsync);
        await page.InvokeAsync(page.Instance.RefreshAsync);
        JSInterop.Invocations.Count(i => i.Identifier == "zebdaOrderAlert.beep").ShouldBe(0);

        await page.InvokeAsync(page.Instance.RefreshAsync);
        JSInterop.Invocations.Count(i => i.Identifier == "zebdaOrderAlert.beep").ShouldBe(1);
    }

    [Fact]
    public async Task Refresh_StaysSilent_WhenTheToneIsOff_AndTheSwitchStoresTheChoice()
    {
        var older = OrderFakes.ListItem(placedAt: new DateTimeOffset(2026, 12, 15, 10, 0, 0, TimeSpan.Zero));
        var newer = OrderFakes.ListItem(placedAt: new DateTimeOffset(2026, 12, 15, 11, 0, 0, TimeSpan.Zero));
        GivenOrders(OrderFakes.Page(older), OrderFakes.Page(newer, older));
        JSInterop.Setup<bool>("zebdaOrderAlert.isEnabled").SetResult(false);
        JSInterop.SetupVoid("zebdaOrderAlert.setEnabled", _ => true).SetVoidResult();
        Navigation.NavigateTo("/orders");
        var host = RenderWithProviders<Orders>();
        var page = host.FindComponent<Orders>();

        await page.InvokeAsync(page.Instance.RefreshAsync);
        JSInterop.Invocations.Count(i => i.Identifier == "zebdaOrderAlert.beep").ShouldBe(0);

        await host.Find(".sound-switch input").ChangeAsync(true);
        JSInterop.VerifyInvoke("zebdaOrderAlert.setEnabled").Arguments.ShouldBe([true]);
    }

    [Fact]
    public async Task FailedRefresh_KeepsTheRows()
    {
        var item = OrderFakes.ListItem();
        GivenOrders(OrderFakes.Page(item));
        Navigation.NavigateTo("/orders");
        var host = RenderWithProviders<Orders>();
        host.WaitForAssertion(() => host.FindAll(".order-link").Count.ShouldBe(1));
        Api.AdminListOrdersAsync(
                Arg.Any<IEnumerable<OrderStatus>?>(), Arg.Any<DateTimeOffset?>(), Arg.Any<DateTimeOffset?>(), Arg.Any<string?>(), Arg.Any<bool?>(),
                Arg.Any<Guid?>(), Arg.Any<int?>(), Arg.Any<int?>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new HttpRequestException("down"));
        var page = host.FindComponent<Orders>();

        await page.InvokeAsync(page.Instance.RefreshAsync);

        host.FindAll(".order-link").Count.ShouldBe(1);
    }

    private int ListCalls() => Api.ReceivedCalls().Count(c => c.GetMethodInfo().Name == nameof(IZebdaApiClient.AdminListOrdersAsync));

    private void CallsShouldStay(int expected)
    {
        Thread.Sleep(50);
        ListCalls().ShouldBe(expected);
    }
}

/// <summary>P4 AC 15 (A06): actions exactly as the API returns them, confirmations with reasons, reload after 409, tel/WhatsApp links only unmasked.</summary>
public sealed class OrderDetailsPageTests : ComponentTestBase
{
    private IRenderedComponent<ProvidersHost> RenderOrder(AdminOrderDetails order) =>
        Render<ProvidersHost>(p => p.AddChildContent<OrderDetailsPage>(e => e.Add(x => x.Id, order.Id)));

    private AdminOrderDetails Given(AdminOrderDetails order)
    {
        Api.AdminGetOrderAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);
        return order;
    }

    [Fact]
    public void ShowsTheOrder_TotalsItemsAndHistory()
    {
        SignInWith(AdminPermissions.OrdersRead);
        var order = Given(OrderFakes.Details());

        var host = RenderOrder(order);

        host.WaitForAssertion(() => host.FindAll(".order-title").Count.ShouldBe(1));
        var text = TextOf(host);
        text.ShouldContain("ZB-260042");
        text.ShouldContain(OrderLabels.Status(OrderStatus.Pending));
        text.ShouldContain("لبن كامل الدسم — ١ لتر");
        text.ShouldContain("MILK-1L");
        text.ShouldContain("البيت");
        text.ShouldContain("بجوار المسجد");
        text.ShouldContain("الدور التالت");
        text.ShouldContain(OrderLabels.ToCollect);
        text.ShouldContain(MoneyFormat.Format(27_500));
        text.ShouldContain("كود خصم: كود الخصم ZEBDA10");
        text.ShouldContain("مسؤول الطلبات");
        text.ShouldContain("اتصلنا بالعميل");
        text.ShouldContain(OrderLabels.Actor(OrderActorType.Customer));
        host.Find(".print-slip").GetAttribute("href").ShouldBe($"/orders/{order.Id}/packing-slip");
    }

    [Fact]
    public void Credit_IsShownOnce_AndTheLinesAddUpToTheTotal()
    {
        SignInWith(AdminPermissions.OrdersRead);
        var order = Given(CreditOrder(credit: 1_500, deliveryFee: 2_500, total: 26_000));

        var page = RenderOrder(order);
        page.WaitForAssertion(() => page.FindAll(".order-title").Count.ShouldBe(1));

        TotalsShouldAddUp(page, order);
        var discount = page.FindAll(".order-discount").ShouldHaveSingleItem();
        discount.TextContent.ShouldContain("خصم الألبان");
        discount.TextContent.ShouldContain(MoneyFormat.Format(-2_000));
    }

    [Fact]
    public void CreditThatPaysTheWholeOrder_IsShownOnce_WithNothingToCollect()
    {
        SignInWith(AdminPermissions.OrdersRead);
        var order = Given(CreditOrder(credit: 25_000, deliveryFee: 0, total: 0));

        var page = RenderOrder(order);
        page.WaitForAssertion(() => page.FindAll(".order-title").Count.ShouldBe(1));

        TotalsShouldAddUp(page, order);
        page.Find(".order-total .money").TextContent.ShouldBe("0.00 ج.م");
        page.Find(".order-collect .money").TextContent.ShouldBe("0.00 ج.م");
    }

    /// <summary>27,000 of goods with a promotion of 2,000 and credit, as the API returns it: the credit is a discount row and <c>creditApplied</c>.</summary>
    private static AdminOrderDetails CreditOrder(long credit, long deliveryFee, long total)
    {
        var order = OrderFakes.Details();
        order.PromoCode = null;
        order.Discounts =
        [
            new AdminOrderDiscount { Source = OrderDiscountSource.Promotion, Label = "خصم الألبان", Amount = 2_000 },
            new AdminOrderDiscount { Source = OrderDiscountSource.RewardCredit, Label = "رصيد المكافآت", Amount = credit },
        ];
        order.CreditApplied = credit;
        order.DeliveryFee = deliveryFee;
        order.Total = total;
        return order;
    }

    private static void TotalsShouldAddUp(IRenderedComponent<ProvidersHost> page, AdminOrderDetails order)
    {
        var rows = page.FindAll(".order-totals tbody tr");
        var amounts = rows.Select(r => Piastres(r.QuerySelector(".money")!.TextContent)).ToList();

        amounts[..^1].Sum().ShouldBe(order.Total);
        amounts[^1].ShouldBe(order.Total);
        amounts.Count(a => a == -order.CreditApplied).ShouldBe(1);
        rows.Count(r => r.TextContent.Contains("رصيد", StringComparison.Ordinal)).ShouldBe(1);
        rows.Count(r => r.TextContent.Contains("رصيد مستخدم", StringComparison.Ordinal)).ShouldBe(1);
    }

    /// <summary>The shown amount (<c>-15.00 ج.م</c> with isolates) back in piastres.</summary>
    private static long Piastres(string shown) =>
        long.Parse(string.Concat(shown.Where(c => char.IsAsciiDigit(c) || c == '-')), System.Globalization.CultureInfo.InvariantCulture);

    [Fact]
    public void UnmaskedPhone_HasCallAndWhatsAppLinks()
    {
        SignInWith(AdminPermissions.OrdersRead, AdminPermissions.CustomersPii);
        var order = Given(OrderFakes.Details(phone: "+201001234567"));

        var host = RenderOrder(order);

        host.WaitForAssertion(() => host.FindAll(".call-link").Count.ShouldBe(1));
        host.Find(".call-link").GetAttribute("href").ShouldBe("tel:+201001234567");
        host.Find(".whatsapp-link").GetAttribute("href").ShouldBe("https://wa.me/201001234567");
    }

    [Fact]
    public void MaskedPhone_HasNoLinks()
    {
        SignInWith(AdminPermissions.OrdersRead);
        var order = Given(OrderFakes.Details(phone: "+20 10x xxx xx67"));

        var host = RenderOrder(order);

        host.WaitForAssertion(() => host.FindAll(".customer-phone").Count.ShouldBe(1));
        host.FindAll(".call-link").ShouldBeEmpty();
        host.FindAll(".whatsapp-link").ShouldBeEmpty();
    }

    [Fact]
    public void Buttons_FollowTheApi_NotTheClient()
    {
        SignInWith(AdminPermissions.OrdersRead);
        var order = Given(OrderFakes.Details(OrderStatus.Delivered, next: [], canCancel: false, canReturn: true));

        var host = RenderOrder(order);

        host.WaitForAssertion(() => host.FindAll(".action-return").Count.ShouldBe(1));
        host.FindAll(".action-cancel").ShouldBeEmpty();
        host.FindAll("[class*='action-status-']").ShouldBeEmpty();
    }

    [Fact]
    public void NoActions_ForAReadOnlyOrder()
    {
        SignInWith(AdminPermissions.OrdersRead);
        var order = Given(OrderFakes.Details(OrderStatus.Cancelled, next: [], canCancel: false));

        var host = RenderOrder(order);

        host.WaitForAssertion(() => host.FindAll(".order-title").Count.ShouldBe(1));
        host.FindAll(".order-actions").ShouldBeEmpty();
    }

    [Fact]
    public void ForwardStatus_IsConfirmed_SentWithTheOptionalReason_AndReloads()
    {
        SignInWith(AdminPermissions.OrdersRead, AdminPermissions.OrdersStatus);
        var order = Given(OrderFakes.Details());
        var host = RenderOrder(order);
        host.WaitForAssertion(() => host.FindAll(".action-status-Confirmed").Count.ShouldBe(1));

        host.Find(".action-status-Confirmed").Click();
        host.WaitForAssertion(() => host.FindAll(".order-action-dialog").Count.ShouldBe(1));
        TextOf(host).ShouldContain("تغيير حالة الطلب إلى «تم التأكيد»؟");
        host.Find(".confirm-action").Click();

        host.WaitForAssertion(() => Api.Received().AdminChangeOrderStatusAsync(
            order.Id,
            Arg.Is<AdminChangeOrderStatusRequest>(r => r.ToStatus == OrderStatus.Confirmed && r.Reason == null),
            Arg.Any<CancellationToken>()));
        host.WaitForAssertion(() => Api.Received(2).AdminGetOrderAsync(order.Id, Arg.Any<CancellationToken>()));
    }

    [Fact]
    public async Task BackingOutOfTheDialog_CallsNothing()
    {
        SignInWith(AdminPermissions.OrdersRead, AdminPermissions.OrdersStatus);
        var order = Given(OrderFakes.Details());
        var host = RenderOrder(order);
        host.WaitForAssertion(() => host.FindAll(".action-status-Confirmed").Count.ShouldBe(1));

        host.Find(".action-status-Confirmed").Click();
        host.WaitForAssertion(() => host.FindAll(".cancel-action").Count.ShouldBe(1));
        host.Find(".cancel-action").Click();

        host.WaitForAssertion(() => host.FindAll(".order-action-dialog").ShouldBeEmpty());
        await Api.DidNotReceive().AdminChangeOrderStatusAsync(Arg.Any<Guid>(), Arg.Any<AdminChangeOrderStatusRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Cancel_RequiresAReason_ThenSendsItTrimmed()
    {
        SignInWith(AdminPermissions.OrdersRead, AdminPermissions.OrdersCancel);
        var order = Given(OrderFakes.Details());
        var host = RenderOrder(order);
        host.WaitForAssertion(() => host.FindAll(".action-cancel").Count.ShouldBe(1));

        host.Find(".action-cancel").Click();
        host.WaitForAssertion(() => host.FindAll(".confirm-action").Count.ShouldBe(1));
        host.Find(".confirm-action").Click();
        host.WaitForAssertion(() => TextOf(host).ShouldContain(OrderActionDialog.ReasonMissing));
        await Api.DidNotReceive().AdminCancelOrderAsync(Arg.Any<Guid>(), Arg.Any<AdminOrderReasonRequest>(), Arg.Any<CancellationToken>());

        host.Find(".field-reason textarea").Change("  العميل لا يرد  ");
        host.Find(".confirm-action").Click();

        host.WaitForAssertion(() => Api.Received().AdminCancelOrderAsync(
            order.Id,
            Arg.Is<AdminOrderReasonRequest>(r => r.Reason == "العميل لا يرد"),
            Arg.Any<CancellationToken>()));
    }

    [Fact]
    public void Return_SendsTheReason()
    {
        SignInWith(AdminPermissions.OrdersRead, AdminPermissions.OrdersCancel);
        var order = Given(OrderFakes.Details(OrderStatus.Delivered, next: [], canCancel: false, canReturn: true));
        var host = RenderOrder(order);
        host.WaitForAssertion(() => host.FindAll(".action-return").Count.ShouldBe(1));

        host.Find(".action-return").Click();
        host.WaitForAssertion(() => host.FindAll(".field-reason textarea").Count.ShouldBe(1));
        host.Find(".field-reason textarea").Change("منتج تالف");
        host.Find(".confirm-action").Click();

        host.WaitForAssertion(() => Api.Received().AdminReturnOrderAsync(
            order.Id,
            Arg.Is<AdminOrderReasonRequest>(r => r.Reason == "منتج تالف"),
            Arg.Any<CancellationToken>()));
    }

    [Fact]
    public void Conflict_ShowsTheProblemTitle_AndReloadsTheOrder()
    {
        SignInWith(AdminPermissions.OrdersRead, AdminPermissions.OrdersStatus);
        var order = Given(OrderFakes.Details());
        Api.AdminChangeOrderStatusAsync(order.Id, Arg.Any<AdminChangeOrderStatusRequest>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(FakeApi.Problem(409, "order.invalid_transition", "لا يمكن نقل الطلب إلى هذه الحالة"));
        var host = RenderOrder(order);
        host.WaitForAssertion(() => host.FindAll(".action-status-Confirmed").Count.ShouldBe(1));

        host.Find(".action-status-Confirmed").Click();
        host.WaitForAssertion(() => host.FindAll(".confirm-action").Count.ShouldBe(1));
        host.Find(".confirm-action").Click();

        host.WaitForAssertion(() => TextOf(host).ShouldContain("لا يمكن نقل الطلب إلى هذه الحالة"));
        host.WaitForAssertion(() => Api.Received(2).AdminGetOrderAsync(order.Id, Arg.Any<CancellationToken>()));
    }

    [Fact]
    public void CancellationReason_IsLabelledAsCancellation()
    {
        SignInWith(AdminPermissions.OrdersRead);
        var order = OrderFakes.Details(OrderStatus.Cancelled, next: [], canCancel: false);
        order.CancellationReason = "العميل لا يرد";
        Given(order);

        var host = RenderOrder(order);

        host.WaitForAssertion(() => host.FindAll(".cancellation-reason").Count.ShouldBe(1));
        var text = WebUtility.HtmlDecode(host.Find(".cancellation-reason").TextContent);
        text.ShouldContain("سبب الإلغاء: العميل لا يرد");
        text.ShouldNotContain("الإرجاع");
    }

    [Fact]
    public void MissingOrder_ShowsAWarning()
    {
        SignInWith(AdminPermissions.OrdersRead);
        var id = Guid.NewGuid();
        Api.AdminGetOrderAsync(id, Arg.Any<CancellationToken>()).ThrowsAsync(FakeApi.Problem(404, "common.not_found", "غير موجود"));

        var host = Render<ProvidersHost>(p => p.AddChildContent<OrderDetailsPage>(e => e.Add(x => x.Id, id)));

        host.WaitForAssertion(() => host.FindAll(".order-missing").Count.ShouldBe(1));
    }
}

/// <summary>D-054: the packing slip renders the order for print and calls window.print() once.</summary>
public sealed class PackingSlipPageTests : ComponentTestBase
{
    [Fact]
    public void RendersItemsAndTheAmountToCollect_ThenPrintsOnce()
    {
        SignInWith(AdminPermissions.OrdersRead);
        var order = OrderFakes.Details(phone: "+20 10x xxx xx67");
        Api.AdminGetOrderAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);
        JSInterop.SetupVoid("print").SetVoidResult();

        var page = Render<PackingSlip>(p => p.Add(x => x.Id, order.Id));

        page.WaitForAssertion(() => page.FindAll(".packing-slip").Count.ShouldBe(1));
        var text = WebUtility.HtmlDecode(page.Markup);
        text.ShouldContain("ZB-260042");
        text.ShouldContain("MILK-1L");
        text.ShouldContain("+20 10x xxx xx67");
        text.ShouldContain(MoneyFormat.Format(27_500));
        text.ShouldContain(MoneyFormat.Format(-2_000));
        page.FindAll(".packing-slip-items tbody tr").Count.ShouldBe(1);
        page.Render();
        JSInterop.Invocations.Count(i => i.Identifier == "print").ShouldBe(1);
    }

    [Fact]
    public void PrintLayout_HasNoNavigation()
    {
        var layout = Render<PrintLayout>(p => p.Add(l => l.Body, (RenderFragment)(b => b.AddContent(0, "slip"))));

        layout.FindAll("nav").ShouldBeEmpty();
        layout.FindComponents<MudNavMenu>().ShouldBeEmpty();
        layout.FindComponents<MudAppBar>().ShouldBeEmpty();
        layout.Find("main.print-page").TextContent.ShouldBe("slip");
    }

    [Fact]
    public void MissingOrder_DoesNotPrint()
    {
        SignInWith(AdminPermissions.OrdersRead);
        var id = Guid.NewGuid();
        Api.AdminGetOrderAsync(id, Arg.Any<CancellationToken>()).ThrowsAsync(FakeApi.Problem(404, "common.not_found", "غير موجود"));

        var page = Render<PackingSlip>(p => p.Add(x => x.Id, id));

        page.WaitForAssertion(() => page.FindAll(".packing-slip-missing").Count.ShouldBe(1));
        JSInterop.Invocations.Count(i => i.Identifier == "print").ShouldBe(0);
    }
}

/// <summary>P4 AC 15 (A11 «الاستخدامات»): status filter, paging, link to the order only with orders.read.</summary>
public sealed class PromoCodeRedemptionsTabTests : ComponentTestBase
{
    private static PromoCodeRedemptionResponse Redemption(PromoCodeRedemptionStatus status, string? number = "ZB-260007") => new()
    {
        Id = Guid.NewGuid(),
        OrderId = Guid.NewGuid(),
        OrderNumber = number,
        CustomerId = Guid.NewGuid(),
        CustomerName = number is null ? null : "منى أحمد",
        Amount = 1_500,
        Status = status,
        CreatedAt = new DateTimeOffset(2026, 12, 15, 10, 0, 0, TimeSpan.Zero),
    };

    private void Given(Guid codeId, int total, params PromoCodeRedemptionResponse[] items) =>
        Api.AdminListPromoCodeRedemptionsAsync(codeId, Arg.Any<PromoCodeRedemptionStatus?>(), Arg.Any<int?>(), Arg.Any<int?>(), Arg.Any<CancellationToken>())
            .Returns(new PagedResponseOfPromoCodeRedemptionResponse { Items = items, Page = 1, PageSize = 20, TotalCount = total });

    [Fact]
    public void Rows_LinkToTheOrder_WithOrdersRead()
    {
        var codeId = Guid.NewGuid();
        var applied = Redemption(PromoCodeRedemptionStatus.Applied);
        Given(codeId, 2, applied, Redemption(PromoCodeRedemptionStatus.Reversed, number: null));

        var host = Render<ProvidersHost>(p => p.AddChildContent<PromoCodeRedemptions>(e => e.Add(x => x.PromoCodeId, codeId).Add(x => x.CanOpenOrders, true)));

        host.WaitForAssertion(() => host.FindAll(".redemption-order-link").Count.ShouldBe(2));
        host.Find(".redemption-order-link").GetAttribute("href").ShouldBe($"/orders/{applied.OrderId}");
        var text = TextOf(host);
        text.ShouldContain("ZB-260007");
        text.ShouldContain("منى أحمد");
        text.ShouldContain(OrderLabels.Redemption(PromoCodeRedemptionStatus.Applied));
        text.ShouldContain(OrderLabels.Redemption(PromoCodeRedemptionStatus.Reversed));
        text.ShouldContain(MoneyFormat.Format(1_500));
        Api.Received().AdminListPromoCodeRedemptionsAsync(codeId, null, 1, PromoCodeRedemptions.PageSize, Arg.Any<CancellationToken>());
    }

    [Fact]
    public void WithoutOrdersRead_NumbersAreText()
    {
        var codeId = Guid.NewGuid();
        Given(codeId, 1, Redemption(PromoCodeRedemptionStatus.Applied));

        var host = Render<ProvidersHost>(p => p.AddChildContent<PromoCodeRedemptions>(e => e.Add(x => x.PromoCodeId, codeId)));

        host.WaitForAssertion(() => host.FindAll(".redemption-order-number").Count.ShouldBe(1));
        host.FindAll(".redemption-order-link").ShouldBeEmpty();
    }

    [Fact]
    public async Task StatusFilterAndPaging_AreSentToTheApi()
    {
        var codeId = Guid.NewGuid();
        Given(codeId, 45, Redemption(PromoCodeRedemptionStatus.Applied));
        var host = Render<ProvidersHost>(p => p.AddChildContent<PromoCodeRedemptions>(e => e.Add(x => x.PromoCodeId, codeId)));
        var select = host.FindComponent<MudSelect<string>>();

        await host.InvokeAsync(() => select.Instance.ValueChanged.InvokeAsync(nameof(PromoCodeRedemptionStatus.Reversed)));
        await Api.Received().AdminListPromoCodeRedemptionsAsync(codeId, PromoCodeRedemptionStatus.Reversed, 1, PromoCodeRedemptions.PageSize, Arg.Any<CancellationToken>());

        var pagination = host.FindComponent<MudPagination>();
        await host.InvokeAsync(() => pagination.Instance.SelectedChanged.InvokeAsync(2));
        await Api.Received().AdminListPromoCodeRedemptionsAsync(codeId, PromoCodeRedemptionStatus.Reversed, 2, PromoCodeRedemptions.PageSize, Arg.Any<CancellationToken>());
    }

    [Fact]
    public void Empty_ShowsTheEmptyState()
    {
        var codeId = Guid.NewGuid();
        Given(codeId, 0);

        var host = Render<ProvidersHost>(p => p.AddChildContent<PromoCodeRedemptions>(e => e.Add(x => x.PromoCodeId, codeId)));

        host.WaitForAssertion(() => TextOf(host).ShouldContain("لم يُستخدم الكود بعد"));
    }
}

/// <summary>A05 status chips: icon + Arabic text with the semantic colour.</summary>
public sealed class OrderStatusChipTests : ComponentTestBase
{
    [Theory]
    [InlineData(OrderStatus.Pending, Color.Warning)]
    [InlineData(OrderStatus.Confirmed, Color.Info)]
    [InlineData(OrderStatus.Preparing, Color.Info)]
    [InlineData(OrderStatus.OutForDelivery, Color.Info)]
    [InlineData(OrderStatus.Delivered, Color.Success)]
    [InlineData(OrderStatus.Cancelled, Color.Error)]
    [InlineData(OrderStatus.Returned, Color.Error)]
    public void EveryStatus_HasItsLabelColourAndIcon(OrderStatus status, Color color)
    {
        var chip = Render<OrderStatusChip>(p => p.Add(x => x.Status, status));

        var mud = chip.FindComponent<MudChip<string>>().Instance;
        mud.Color.ShouldBe(color);
        mud.Icon.ShouldBe(OrderLabels.StatusIcon(status));
        WebUtility.HtmlDecode(chip.Markup).ShouldContain(OrderLabels.Status(status));
    }

    [Fact]
    public void Labels_AreDistinct()
    {
        OrderLabels.AllStatuses.Select(OrderLabels.Status).Distinct().Count().ShouldBe(7);
        OrderLabels.AllStatuses.Select(OrderLabels.StatusIcon).Distinct().Count().ShouldBe(7);
    }
}

/// <summary>P4: «الطلبات» needs orders.read.</summary>
public sealed class OrdersNavigationTests : ComponentTestBase
{
    private string RenderLayout(params string[] policies)
    {
        var auth = AddAuthorization();
        auth.SetAuthorized("مدير التجربة");
        auth.SetPolicies(policies);
        return WebUtility.HtmlDecode(Render<MainLayout>(p => p.Add(l => l.Body, (RenderFragment)(b => b.AddContent(0, "content")))).Markup);
    }

    [Fact]
    public void OrdersRead_ShowsOrders() => RenderLayout(AdminPermissions.OrdersReadPolicy).ShouldContain("الطلبات");

    [Fact]
    public void WithoutOrdersRead_HidesOrders() => RenderLayout().ShouldNotContain("الطلبات");
}
