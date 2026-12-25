using System.Net;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Zebda.Admin.Components.Dialogs;
using Zebda.Admin.Components.Pages;
using Zebda.Admin.Components.Shared;
using Zebda.ApiClient;
using CustomerDetailsPage = Zebda.Admin.Components.Pages.CustomerDetails;
using OrderDetailsPage = Zebda.Admin.Components.Pages.OrderDetails;

namespace Zebda.Admin.Tests;

internal static class CustomerFakes
{
    public static AdminCustomerListItem ListItem(CustomerStatus status = CustomerStatus.Active, string phone = "+20 100 ••• 4567", string? name = "منى أحمد") => new()
    {
        Id = Guid.NewGuid(),
        FullName = name,
        Phone = phone,
        Status = status,
        OrdersCount = 4,
        TotalSpent = 52_300,
        LastOrderAt = new DateTimeOffset(2026, 12, 15, 10, 0, 0, TimeSpan.Zero),
        CreatedAt = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero),
    };

    public static PagedResponseOfAdminCustomerListItem Page(params AdminCustomerListItem[] items) =>
        new() { Items = items, Page = 1, PageSize = 20, TotalCount = items.Length };

    public static AdminCustomerDetails Details(CustomerStatus status = CustomerStatus.Active, bool masked = false, string? blockedReason = null) => new()
    {
        Id = Guid.NewGuid(),
        FullName = "منى أحمد",
        Phone = masked ? "+20 100 ••• 4567" : "+201001234567",
        Email = masked ? null : "mona@example.com",
        Status = status,
        BlockedReason = blockedReason,
        SignupChannel = SignupChannel.App,
        CreatedAt = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero),
        DeletionRequestedAt = status == CustomerStatus.PendingDeletion ? new DateTimeOffset(2026, 12, 10, 10, 0, 0, TimeSpan.Zero) : null,
        Addresses =
        [
            new AdminCustomerAddress
            {
                Id = Guid.NewGuid(),
                Label = "البيت",
                Governorate = "القاهرة",
                CityArea = "مدينة نصر",
                Street = masked ? null : "شارع عباس العقاد",
                Building = masked ? null : "12",
                Landmark = masked ? null : "بجوار المسجد",
                IsDefault = true,
            },
        ],
        Stats = new AdminCustomerStats { OrdersCount = 4, DeliveredOrdersCount = 3, TotalSpent = 52_300, LastOrderAt = new DateTimeOffset(2026, 12, 15, 10, 0, 0, TimeSpan.Zero) },
        Devices = new AdminCustomerDevices { Count = 2, Platforms = [DevicePlatform.Android, DevicePlatform.IOS] },
    };
}

/// <summary>P4 Part B (B6) AC 13: A07 list — filters in the URL, phones as returned, status chips, rows open the details.</summary>
public sealed class CustomersPageTests : ComponentTestBase
{
    public CustomersPageTests() => SignInWith(AdminPermissions.CustomersRead);

    private NavigationManager Navigation => Services.GetRequiredService<NavigationManager>();

    private void GivenCustomers(PagedResponseOfAdminCustomerListItem page) =>
        Api.AdminListCustomersAsync(Arg.Any<string?>(), Arg.Any<CustomerStatus?>(), Arg.Any<int?>(), Arg.Any<int?>(), Arg.Any<CancellationToken>()).Returns(page);

    [Fact]
    public void UrlFilters_AreSent_Trimmed_WithTheStatusAndPage()
    {
        GivenCustomers(CustomerFakes.Page());
        Navigation.NavigateTo("/customers?q=%20منى%20&status=blocked&page=2");

        RenderWithProviders<Customers>();

        Api.Received().AdminListCustomersAsync("منى", CustomerStatus.Blocked, 2, Customers.PageSize, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("/customers")]
    [InlineData("/customers?status=Bogus")]
    [InlineData("/customers?status=1")]
    public void NoOrInvalidFilters_SendNulls_AndShowTheEmptyState(string url)
    {
        GivenCustomers(CustomerFakes.Page());
        Navigation.NavigateTo(url);

        var host = RenderWithProviders<Customers>();

        Api.Received().AdminListCustomersAsync(null, null, 1, Customers.PageSize, Arg.Any<CancellationToken>());
        TextOf(host).ShouldContain("لا يوجد عملاء");
    }

    [Fact]
    public void Rows_ShowNameMaskedPhoneStatsAndTheStatusChip()
    {
        GivenCustomers(CustomerFakes.Page(CustomerFakes.ListItem(CustomerStatus.Blocked), CustomerFakes.ListItem(name: null)));
        Navigation.NavigateTo("/customers");

        var host = RenderWithProviders<Customers>();

        host.WaitForAssertion(() => host.FindAll(".customer-link").Count.ShouldBe(2));
        var text = TextOf(host);
        text.ShouldContain("منى أحمد");
        text.ShouldContain(CustomerLabels.NoName);
        text.ShouldContain(MoneyFormat.Format(52_300));
        text.ShouldContain(AdminFormat.CairoDateTime(new DateTimeOffset(2026, 12, 15, 10, 0, 0, TimeSpan.Zero)));
        WebUtility.HtmlDecode(host.FindAll(".customer-phone")[0].TextContent).ShouldBe("+20 100 ••• 4567");
        host.FindComponents<CustomerStatusChip>().Select(c => c.Instance.Status).ShouldBe([CustomerStatus.Blocked, CustomerStatus.Active]);
        host.FindAll(".customer-link")[0].GetAttribute("href").ShouldStartWith("/customers/");
    }

    [Fact]
    public void ApplyFilters_WritesTheSelectionToTheUrl_AndResetsThePage()
    {
        GivenCustomers(CustomerFakes.Page());
        Navigation.NavigateTo("/customers?page=3");
        var host = RenderWithProviders<Customers>();

        host.Find(".filter-q input").Change("  01001234567 ");
        host.Find(".apply-filters").Click();

        host.WaitForAssertion(() => Uri.UnescapeDataString(Navigation.Uri).ShouldContain("q=01001234567"));
        var uri = Uri.UnescapeDataString(Navigation.Uri);
        uri.ShouldNotContain("page=");
        uri.ShouldNotContain("status=");
    }

    /// <summary>
    /// The click is awaited: without it the address was read before the page had handled the click. The row is there after the first
    /// render, so nothing has to be ready within the second that bUnit waits.
    /// </summary>
    [Fact]
    public async Task ClickingARow_OpensTheCustomer()
    {
        var item = CustomerFakes.ListItem();
        GivenCustomers(CustomerFakes.Page(item));
        Navigation.NavigateTo("/customers");
        var host = RenderWithProviders<Customers>();

        await host.Find("tr.customer-row").ClickAsync();

        Navigation.Uri.ShouldEndWith($"/customers/{item.Id}");
    }

    [Fact]
    public async Task ManyCustomers_PaginateThroughTheUrl()
    {
        var page = CustomerFakes.Page(CustomerFakes.ListItem());
        page.TotalCount = 45;
        GivenCustomers(page);
        Navigation.NavigateTo("/customers");

        var host = RenderWithProviders<Customers>();

        var pagination = host.FindComponent<MudPagination>();
        await host.InvokeAsync(() => pagination.Instance.SelectedChanged.InvokeAsync(2));

        Navigation.Uri.ShouldContain("page=2");
    }
}

/// <summary>
/// P4 Part B (B6) AC 13: A07 details — tabs, PII as returned, block needs a reason and confirmation, buttons only with
/// <c>customers.manage</c> and never for <c>PendingDeletion</c>/<c>Deleted</c>, 409 shows the API title and reloads.
/// </summary>
public sealed class CustomerDetailsPageTests : ComponentTestBase
{
    private IRenderedComponent<ProvidersHost> RenderCustomer(AdminCustomerDetails customer) =>
        Render<ProvidersHost>(p => p.AddChildContent<CustomerDetailsPage>(e => e.Add(x => x.Id, customer.Id)));

    private AdminCustomerDetails Given(AdminCustomerDetails customer, PagedResponseOfAdminOrderListItem? orders = null)
    {
        Api.AdminGetCustomerAsync(customer.Id, Arg.Any<CancellationToken>()).Returns(customer);
        Api.AdminListCustomerOrdersAsync(customer.Id, Arg.Any<int?>(), Arg.Any<int?>(), Arg.Any<CancellationToken>()).Returns(orders ?? OrderFakes.Page());
        return customer;
    }

    [Fact]
    public void ShowsProfileAddressesStatsAndDevices_Unmasked()
    {
        SignInWith(AdminPermissions.CustomersRead, AdminPermissions.CustomersPii);
        var customer = Given(CustomerFakes.Details());

        var host = RenderCustomer(customer);

        host.WaitForAssertion(() => host.FindAll(".customer-title").Count.ShouldBe(1));
        var text = TextOf(host);
        text.ShouldContain("منى أحمد");
        WebUtility.HtmlDecode(host.Find(".customer-phone").TextContent).ShouldBe("+201001234567");
        text.ShouldContain("mona@example.com");
        text.ShouldContain("شارع عباس العقاد");
        text.ShouldContain("بجوار المسجد");
        text.ShouldContain("العنوان الافتراضي");
        text.ShouldContain(MoneyFormat.Format(52_300));
        host.Find(".stats-orders").TextContent.ShouldBe("4");
        host.Find(".stats-delivered").TextContent.ShouldBe("3");
        host.FindComponent<CustomerStatusChip>().Instance.Status.ShouldBe(CustomerStatus.Active);
        text.ShouldContain("البيانات والعناوين");
        text.ShouldContain("الأجهزة");
    }

    [Fact]
    public void MaskedCustomer_ShowsOnlyWhatTheApiReturned()
    {
        SignInWith(AdminPermissions.CustomersRead);
        var customer = Given(CustomerFakes.Details(masked: true));

        var host = RenderCustomer(customer);

        host.WaitForAssertion(() => host.FindAll(".customer-phone").Count.ShouldBe(1));
        WebUtility.HtmlDecode(host.Find(".customer-phone").TextContent).ShouldBe("+20 100 ••• 4567");
        host.Find(".customer-email").TextContent.ShouldBe("—");
        WebUtility.HtmlDecode(host.Find(".address-line").TextContent).ShouldBe("القاهرة، مدينة نصر");
    }

    [Fact]
    public async Task WithOrdersRead_OrdersAndDevicesTabs_ListAndLinkTheCustomersOrdersAndPlatforms()
    {
        SignInWith(AdminPermissions.CustomersRead, AdminPermissions.OrdersRead);
        var order = OrderFakes.ListItem(OrderStatus.Delivered);
        var customer = Given(CustomerFakes.Details(), OrderFakes.Page(order));

        var host = RenderCustomer(customer);
        host.WaitForAssertion(() => host.FindAll(".customer-tabs").Count.ShouldBe(1));
        await Api.Received().AdminListCustomerOrdersAsync(customer.Id, 1, CustomerDetailsPage.OrdersPageSize, Arg.Any<CancellationToken>());

        host.FindAll(".mud-tab").Single(t => t.TextContent.Contains("الطلبات", StringComparison.Ordinal)).Click();
        host.WaitForAssertion(() => host.FindAll(".customer-orders .order-link").Count.ShouldBe(1));
        host.Find(".customer-orders .order-link").GetAttribute("href").ShouldBe($"/orders/{order.Id}");
        host.FindComponents<OrderStatusChip>().ShouldHaveSingleItem().Instance.Status.ShouldBe(OrderStatus.Delivered);
        await host.Find("tr.customer-order-row").ClickAsync();
        Services.GetRequiredService<NavigationManager>().Uri.ShouldEndWith($"/orders/{order.Id}");

        await host.FindAll(".mud-tab").Single(t => t.TextContent.Contains("الأجهزة", StringComparison.Ordinal)).ClickAsync();
        await host.WaitForAssertionAsync(() => host.FindAll(".device-platform").Count.ShouldBe(2));
        var text = TextOf(host);
        text.ShouldContain("عدد الأجهزة: 2");
        text.ShouldContain(CustomerLabels.Platform(DevicePlatform.Android));
        text.ShouldContain(CustomerLabels.Platform(DevicePlatform.IOS));
        host.FindComponents<MudChip<string>>()
            .Where(c => c.Instance.Class?.Contains("device-platform", StringComparison.Ordinal) == true)
            .Select(c => c.Instance.Icon)
            .ShouldBe([Icons.Material.Outlined.PhoneAndroid, Icons.Material.Outlined.PhoneIphone]);
    }

    [Fact]
    public async Task OrdersTab_WithoutOrdersRead_ShowsOrderNumbersAsText_AndRowsDoNotNavigate()
    {
        SignInWith(AdminPermissions.CustomersRead);
        var order = OrderFakes.ListItem(OrderStatus.Delivered);
        var customer = Given(CustomerFakes.Details(), OrderFakes.Page(order));
        var navigation = Services.GetRequiredService<NavigationManager>();

        var host = RenderCustomer(customer);
        host.WaitForAssertion(() => host.FindAll(".customer-tabs").Count.ShouldBe(1));
        host.FindAll(".mud-tab").Single(t => t.TextContent.Contains("الطلبات", StringComparison.Ordinal)).Click();
        host.WaitForAssertion(() => host.FindAll("tr.customer-order-row").Count.ShouldBe(1));

        host.FindAll("a.order-link").ShouldBeEmpty();
        host.FindAll(".customer-orders a").ShouldBeEmpty();
        host.Find(".customer-orders .order-number").TextContent.ShouldBe(order.OrderNumber);
        host.FindComponent<MudTable<AdminOrderListItem>>().Instance.Hover.ShouldBeFalse();
        var before = navigation.Uri;
        await host.Find("tr.customer-order-row").ClickAsync();
        navigation.Uri.ShouldBe(before);
    }

    [Fact]
    public void WithoutCustomersManage_NoBlockOrUnblockButtons()
    {
        SignInWith(AdminPermissions.CustomersRead);
        var customer = Given(CustomerFakes.Details());

        var host = RenderCustomer(customer);

        host.WaitForAssertion(() => host.FindAll(".customer-title").Count.ShouldBe(1));
        host.FindAll(".action-block").ShouldBeEmpty();
        host.FindAll(".action-unblock").ShouldBeEmpty();
    }

    [Theory]
    [InlineData(CustomerStatus.Active, true, false)]
    [InlineData(CustomerStatus.Blocked, false, true)]
    [InlineData(CustomerStatus.PendingDeletion, false, false)]
    [InlineData(CustomerStatus.Deleted, false, false)]
    public void WithCustomersManage_ButtonsFollowTheStatus(CustomerStatus status, bool block, bool unblock)
    {
        SignInWith(AdminPermissions.CustomersRead, AdminPermissions.CustomersManage);
        var customer = Given(CustomerFakes.Details(status));

        var host = RenderCustomer(customer);

        host.WaitForAssertion(() => host.FindAll(".customer-title").Count.ShouldBe(1));
        host.FindAll(".action-block").Count.ShouldBe(block ? 1 : 0);
        host.FindAll(".action-unblock").Count.ShouldBe(unblock ? 1 : 0);
    }

    [Fact]
    public async Task Block_RequiresAReason_ThenSendsItTrimmed_AndReloads()
    {
        SignInWith(AdminPermissions.CustomersRead, AdminPermissions.CustomersManage);
        var customer = Given(CustomerFakes.Details());
        var host = RenderCustomer(customer);
        host.WaitForAssertion(() => host.FindAll(".action-block").Count.ShouldBe(1));

        host.Find(".action-block").Click();
        host.WaitForAssertion(() => host.FindAll(".customer-status-dialog").Count.ShouldBe(1));
        TextOf(host).ShouldContain("سيتم إيقاف الحساب");
        host.Find(".confirm-action").Click();
        host.WaitForAssertion(() => TextOf(host).ShouldContain(CustomerStatusDialog.ReasonMissing));
        await Api.DidNotReceive().AdminBlockCustomerAsync(Arg.Any<Guid>(), Arg.Any<AdminBlockCustomerRequest>(), Arg.Any<CancellationToken>());

        host.Find(".field-block-reason textarea").Change("  عميل مسيء  ");
        host.Find(".confirm-action").Click();

        host.WaitForAssertion(() => Api.Received().AdminBlockCustomerAsync(
            customer.Id,
            Arg.Is<AdminBlockCustomerRequest>(r => r.Reason == "عميل مسيء"),
            Arg.Any<CancellationToken>()));
        host.WaitForAssertion(() => Api.Received(2).AdminGetCustomerAsync(customer.Id, Arg.Any<CancellationToken>()));
    }

    [Fact]
    public async Task BackingOutOfTheBlockDialog_CallsNothing()
    {
        SignInWith(AdminPermissions.CustomersRead, AdminPermissions.CustomersManage);
        var customer = Given(CustomerFakes.Details());
        var host = RenderCustomer(customer);
        host.WaitForAssertion(() => host.FindAll(".action-block").Count.ShouldBe(1));

        host.Find(".action-block").Click();
        host.WaitForAssertion(() => host.FindAll(".cancel-action").Count.ShouldBe(1));
        host.Find(".cancel-action").Click();

        host.WaitForAssertion(() => host.FindAll(".customer-status-dialog").ShouldBeEmpty());
        await Api.DidNotReceive().AdminBlockCustomerAsync(Arg.Any<Guid>(), Arg.Any<AdminBlockCustomerRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public void Unblock_IsConfirmed_WithoutAReason_AndReloads()
    {
        SignInWith(AdminPermissions.CustomersRead, AdminPermissions.CustomersManage);
        var customer = Given(CustomerFakes.Details(CustomerStatus.Blocked, blockedReason: "عميل مسيء"));
        var host = RenderCustomer(customer);
        host.WaitForAssertion(() => host.FindAll(".action-unblock").Count.ShouldBe(1));
        WebUtility.HtmlDecode(host.Find(".blocked-reason").TextContent).ShouldContain("سبب الإيقاف: عميل مسيء");

        host.Find(".action-unblock").Click();
        host.WaitForAssertion(() => host.FindAll(".customer-status-dialog").Count.ShouldBe(1));
        host.FindAll(".field-block-reason").ShouldBeEmpty();
        host.Find(".confirm-action").Click();

        host.WaitForAssertion(() => Api.Received().AdminUnblockCustomerAsync(customer.Id, Arg.Any<CancellationToken>()));
        host.WaitForAssertion(() => Api.Received(2).AdminGetCustomerAsync(customer.Id, Arg.Any<CancellationToken>()));
    }

    [Fact]
    public void Conflict_ShowsTheProblemTitle_AndReloadsTheCustomer()
    {
        SignInWith(AdminPermissions.CustomersRead, AdminPermissions.CustomersManage);
        var customer = Given(CustomerFakes.Details());
        Api.AdminBlockCustomerAsync(customer.Id, Arg.Any<AdminBlockCustomerRequest>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(FakeApi.Problem(409, "customer.status_transition_invalid", "لا يمكن تغيير حالة هذا العميل"));
        var host = RenderCustomer(customer);
        host.WaitForAssertion(() => host.FindAll(".action-block").Count.ShouldBe(1));

        host.Find(".action-block").Click();
        host.WaitForAssertion(() => host.FindAll(".field-block-reason textarea").Count.ShouldBe(1));
        host.Find(".field-block-reason textarea").Change("سبب");
        host.Find(".confirm-action").Click();

        host.WaitForAssertion(() => TextOf(host).ShouldContain("لا يمكن تغيير حالة هذا العميل"));
        host.WaitForAssertion(() => Api.Received(2).AdminGetCustomerAsync(customer.Id, Arg.Any<CancellationToken>()));
    }

    [Fact]
    public void MissingCustomer_ShowsAWarning_AndLoadsNoOrders()
    {
        SignInWith(AdminPermissions.CustomersRead);
        var id = Guid.NewGuid();
        Api.AdminGetCustomerAsync(id, Arg.Any<CancellationToken>()).ThrowsAsync(FakeApi.Problem(404, "common.not_found", "العنصر المطلوب غير موجود"));

        var host = Render<ProvidersHost>(p => p.AddChildContent<CustomerDetailsPage>(e => e.Add(x => x.Id, id)));

        host.WaitForAssertion(() => host.FindAll(".customer-missing").Count.ShouldBe(1));
        Api.DidNotReceive().AdminListCustomerOrdersAsync(Arg.Any<Guid>(), Arg.Any<int?>(), Arg.Any<int?>(), Arg.Any<CancellationToken>());
    }
}

/// <summary>P4 Part B (B6) AC 13: customer status chips are icon + text with the 09 A07 labels and semantic colours.</summary>
public sealed class CustomerStatusChipTests : ComponentTestBase
{
    [Theory]
    [InlineData(CustomerStatus.Active, "نشط", Color.Success)]
    [InlineData(CustomerStatus.Blocked, "موقوف", Color.Error)]
    [InlineData(CustomerStatus.PendingDeletion, "طلب حذف", Color.Warning)]
    [InlineData(CustomerStatus.Deleted, "محذوف", Color.Default)]
    public void Chip_HasTheLabelIconAndColour(CustomerStatus status, string label, Color color)
    {
        var chip = Render<CustomerStatusChip>(p => p.Add(c => c.Status, status));

        var mud = chip.FindComponent<MudChip<string>>();
        mud.Instance.Color.ShouldBe(color);
        mud.Instance.Icon.ShouldBe(CustomerLabels.StatusIcon(status));
        mud.Instance.Icon.ShouldNotBeNullOrEmpty();
        WebUtility.HtmlDecode(chip.Markup).ShouldContain(label);
        chip.FindAll("svg").ShouldNotBeEmpty();
    }

    [Fact]
    public void Icons_FollowThe09Catalogue()
    {
        CustomerLabels.StatusIcon(CustomerStatus.Active).ShouldBe(Icons.Material.Outlined.CheckCircle);
        CustomerLabels.StatusIcon(CustomerStatus.Blocked).ShouldBe(Icons.Material.Outlined.Block);
        CustomerLabels.StatusIcon(CustomerStatus.PendingDeletion).ShouldBe(Icons.Material.Outlined.Schedule);
        CustomerLabels.StatusIcon(CustomerStatus.Deleted).ShouldBe(Icons.Material.Outlined.PersonOff);
        CustomerLabels.AllStatuses.Select(CustomerLabels.Status).Distinct().Count().ShouldBe(4);
    }

    [Fact]
    public void Labels_CoverChannelsPlatformsAndMissingNames()
    {
        CustomerLabels.Channel(SignupChannel.App).ShouldBe("التطبيق");
        CustomerLabels.Channel(SignupChannel.Web).ShouldBe("الموقع");
        CustomerLabels.Platform(DevicePlatform.Web).ShouldBe("ويب");
        CustomerLabels.PlatformIcon(DevicePlatform.Web).ShouldBe(Icons.Material.Outlined.Language);
        CustomerLabels.Name("  ").ShouldBe(CustomerLabels.NoName);
        CustomerLabels.CanBlock(CustomerStatus.Active).ShouldBeTrue();
        CustomerLabels.CanUnblock(CustomerStatus.Blocked).ShouldBeTrue();
        CustomerLabels.CanBlock(CustomerStatus.PendingDeletion).ShouldBeFalse();
        CustomerLabels.CanUnblock(CustomerStatus.Deleted).ShouldBeFalse();
    }
}

/// <summary>P4 Part B (B6): A06 links the customer name to A07 only with <c>customers.read</c>.</summary>
public sealed class OrderCustomerLinkTests : ComponentTestBase
{
    private IRenderedComponent<ProvidersHost> RenderOrder(AdminOrderDetails order)
    {
        Api.AdminGetOrderAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);
        return Render<ProvidersHost>(p => p.AddChildContent<OrderDetailsPage>(e => e.Add(x => x.Id, order.Id)));
    }

    [Fact]
    public void WithCustomersRead_TheNameLinksToTheCustomer()
    {
        SignInWith(AdminPermissions.OrdersRead, AdminPermissions.CustomersRead);
        var order = OrderFakes.Details();

        var host = RenderOrder(order);

        host.WaitForAssertion(() => host.FindAll("a.customer-link").Count.ShouldBe(1));
        host.Find("a.customer-link").GetAttribute("href").ShouldBe($"/customers/{order.Customer.Id}");
    }

    [Fact]
    public void WithoutCustomersRead_TheNameIsPlainText()
    {
        SignInWith(AdminPermissions.OrdersRead);
        var order = OrderFakes.Details();

        var host = RenderOrder(order);

        host.WaitForAssertion(() => host.FindAll(".customer-name").Count.ShouldBe(1));
        host.FindAll("a.customer-link").ShouldBeEmpty();
        WebUtility.HtmlDecode(host.Find(".customer-name").TextContent).ShouldBe("منى أحمد");
    }
}

/// <summary>P4 Part B (B6): «العملاء» appears in the navigation only with <c>customers.read</c>.</summary>
public sealed class CustomerNavigationTests : ComponentTestBase
{
    private string RenderLayout(params string[] policies)
    {
        var auth = AddAuthorization();
        auth.SetAuthorized("مدير التجربة");
        auth.SetPolicies(policies);
        var layout = Render<Zebda.Admin.Components.Layout.MainLayout>(p => p.Add(l => l.Body, (RenderFragment)(b => b.AddContent(0, "content"))));
        return WebUtility.HtmlDecode(layout.Markup);
    }

    [Fact]
    public void CustomersRead_ShowsTheCustomersLink()
    {
        var markup = RenderLayout(AdminPermissions.CustomersReadPolicy);

        markup.ShouldContain("nav-customers");
        markup.ShouldContain("العملاء");
        markup.ShouldContain("href=\"/customers\"");
    }

    [Fact]
    public void WithoutCustomersRead_NoCustomersLink()
    {
        var markup = RenderLayout(AdminPermissions.OrdersReadPolicy);

        markup.ShouldNotContain("nav-customers");
        markup.ShouldNotContain("href=\"/customers\"");
    }
}
