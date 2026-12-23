using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Application.Identity.Contracts;
using Zebda.Domain.Identity;

namespace Zebda.Api.IntegrationTests.Identity;

/// <summary>P4 Part B (B6) AC 9 and AC 10: customers admin list, details, orders, masking, block and unblock.</summary>
[Collection(ApiCollection.Name)]
public class AdminCustomersTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string Tag() => Guid.NewGuid().ToString("N")[..10];

    private async Task<JsonElement> GetOkAsync(HttpClient client, string url)
    {
        var response = await client.GetAsync(url, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        return await response.JsonAsync();
    }

    private static Task<HttpResponseMessage> BlockAsync(HttpClient admin, Guid customerId, string? reason = "  عميل مسيء  ") =>
        admin.PostAsJsonAsync($"/api/v1/admin/customers/{customerId}/block", new { reason }, Ct);

    private static Task<HttpResponseMessage> UnblockAsync(HttpClient admin, Guid customerId) =>
        admin.PostAsync($"/api/v1/admin/customers/{customerId}/unblock", null, Ct);

    private static List<JsonElement> Items(JsonElement page) => page.GetProperty("items").EnumerateArray().ToList();

    [Fact]
    public async Task List_FindsByNamePartCaseInsensitively_AndByPhoneInBothForms_WithStatsFromOrders()
    {
        var tag = Tag();
        var admin = await factory.AdminClientAsync("OrdersManager");
        var catalog = await factory.SuperAdminClientAsync();
        var variantId = await catalog.NewVariantAsync(price: 20_000);
        var buyer = await factory.NewBuyerAsync("سارة " + tag);
        var delivered = await buyer.CheckoutAsync(variantId, 2);
        var deliveredId = delivered.GetProperty("orderId").GetGuid();
        await catalog.AdvanceAsync(deliveredId, "Confirmed", "Preparing", "OutForDelivery", "Delivered");
        var cancelledId = await buyer.CheckoutIdAsync(variantId, 2);
        (await catalog.AdminCancelAsync(cancelledId)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var pendingId = await buyer.CheckoutIdAsync(variantId, 2);
        var lastPlacedAt = (await catalog.AdminOrderAsync(pendingId)).GetProperty("placedAt").GetDateTimeOffset();
        var phone = IdentityTestHelpers.ToE164(buyer.Session.Phone);

        foreach (var q in new[] { tag.ToUpperInvariant(), "سارة " + tag, buyer.Session.Phone, phone })
        {
            var page = await GetOkAsync(admin, $"/api/v1/admin/customers?q={CatalogTestHelpers.Q(q)}");
            var item = Items(page).ShouldHaveSingleItem($"q={q}");
            page.GetProperty("totalCount").GetInt32().ShouldBe(1);
            item.GetProperty("id").GetGuid().ShouldBe(buyer.CustomerId);
            item.GetProperty("fullName").GetString().ShouldBe("سارة " + tag);
            item.GetProperty("phone").GetString().ShouldBe(phone);
            item.GetProperty("status").GetString().ShouldBe("Active");
            item.GetProperty("ordersCount").GetInt32().ShouldBe(3);
            item.GetProperty("totalSpent").GetInt64().ShouldBe(delivered.GetProperty("total").GetInt64());
            item.GetProperty("lastOrderAt").GetDateTimeOffset().ShouldBe(lastPlacedAt);
            item.GetProperty("createdAt").ValueKind.ShouldBe(JsonValueKind.String);
        }

        // A part of a phone number is a name search, so it finds nothing; LIKE wildcards are literal.
        Items(await GetOkAsync(admin, $"/api/v1/admin/customers?q={CatalogTestHelpers.Q(buyer.Session.Phone[3..])}")).ShouldBeEmpty();
        Items(await GetOkAsync(admin, $"/api/v1/admin/customers?q={CatalogTestHelpers.Q(tag[..4] + "%")}")).ShouldBeEmpty();
        Items(await GetOkAsync(admin, $"/api/v1/admin/customers?q={CatalogTestHelpers.Q("_" + tag[1..])}")).ShouldBeEmpty();
    }

    [Fact]
    public async Task List_WithoutCustomersPii_MasksThePhone_ButStillSearchesByPhone()
    {
        var buyer = await factory.NewBuyerAsync("هالة " + Tag());
        var marketing = await factory.AdminClientAsync("MarketingManager");
        var phone = IdentityTestHelpers.ToE164(buyer.Session.Phone);

        var item = Items(await GetOkAsync(marketing, $"/api/v1/admin/customers?q={CatalogTestHelpers.Q(buyer.Session.Phone)}")).ShouldHaveSingleItem();

        item.GetProperty("phone").GetString().ShouldBe(PiiMasking.Mask(phone));
        item.GetProperty("phone").GetString()!.ShouldContain("•••");
        item.GetProperty("ordersCount").GetInt32().ShouldBe(0);
        item.GetProperty("totalSpent").GetInt64().ShouldBe(0);
        item.GetProperty("lastOrderAt").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Fact]
    public async Task List_FiltersByStatus_NewestFirst_WithPaging()
    {
        var tag = Tag();
        var admin = await factory.AdminClientAsync("OrdersManager");
        var first = await factory.SignInCompleteCustomerAsync("أول " + tag);
        var second = await factory.SignInCompleteCustomerAsync("ثاني " + tag);
        var third = await factory.SignInCompleteCustomerAsync("ثالث " + tag);
        (await BlockAsync(admin, second.CustomerId)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await factory.SetCustomerStatusAsync(third.CustomerId, CustomerStatus.PendingDeletion, DateTimeOffset.UtcNow);

        var all = await GetOkAsync(admin, $"/api/v1/admin/customers?q={tag}");
        Items(all).Select(i => i.GetProperty("id").GetGuid()).ShouldBe([third.CustomerId, second.CustomerId, first.CustomerId]);
        Items(all).Select(i => i.GetProperty("status").GetString()).ShouldBe(["PendingDeletion", "Blocked", "Active"]);

        Items(await GetOkAsync(admin, $"/api/v1/admin/customers?q={tag}&status=blocked")).Select(i => i.GetProperty("id").GetGuid()).ShouldBe([second.CustomerId]);
        Items(await GetOkAsync(admin, $"/api/v1/admin/customers?q={tag}&status=Deleted")).ShouldBeEmpty();

        var page2 = await GetOkAsync(admin, $"/api/v1/admin/customers?q={tag}&page=2&pageSize=2");
        page2.GetProperty("totalCount").GetInt32().ShouldBe(3);
        page2.GetProperty("page").GetInt32().ShouldBe(2);
        page2.GetProperty("pageSize").GetInt32().ShouldBe(2);
        Items(page2).Select(i => i.GetProperty("id").GetGuid()).ShouldBe([first.CustomerId]);
    }

    /// <summary>P5 A4b: PostgreSQL cannot store U+0000, so without the rule this is a 500.</summary>
    [Fact]
    public async Task Block_ReasonWithANullCharacter_Is400_OnTheField()
    {
        var customer = await factory.SignInCompleteCustomerAsync();

        var problem = await (await BlockAsync(await factory.SuperAdminClientAsync(), customer.CustomerId, "abc\0def")).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");

        problem.GetProperty("errors").EnumerateObject().Select(p => p.Name).ShouldBe(["reason"]);
    }

    [Theory]
    [InlineData("status=Gone", "status")]
    [InlineData("status=1", "status")]
    [InlineData("page=0", "page")]
    [InlineData("pageSize=101", "pageSize")]
    public async Task List_InvalidQuery_Is400(string query, string field)
    {
        var admin = await factory.AdminClientAsync("OrdersManager");

        var problem = await (await admin.GetAsync($"/api/v1/admin/customers?{query}", Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");

        problem.GetProperty("errors").EnumerateObject().Select(p => p.Name).ShouldBe([field]);
    }

    [Fact]
    public async Task List_QOver100Characters_Is400()
    {
        var admin = await factory.AdminClientAsync("OrdersManager");

        var problem = await (await admin.GetAsync($"/api/v1/admin/customers?q={new string('a', 101)}", Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");

        problem.GetProperty("errors").EnumerateObject().Select(p => p.Name).ShouldBe(["q"]);
    }

    [Fact]
    public async Task Details_WithPii_ShowsProfileAddressesStatsAndDevices()
    {
        var tag = Tag();
        var buyer = await factory.NewBuyerAsync("منى " + tag);
        (await buyer.Client.PutAsJsonAsync("/api/v1/me", new { fullName = "منى " + tag, email = "Mona@Example.com" }, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await buyer.Client.PostAsJsonAsync("/api/v1/me/addresses", new { label = "الشغل", governorate = "الجيزة", cityArea = "الدقي", street = "شارع التحرير" }, Ct))
            .StatusCode.ShouldBe(HttpStatusCode.Created);
        (await buyer.Client.PutAsJsonAsync("/api/v1/me/devices/current", new { deviceId = "ios-" + tag, platform = "iOS", fcmToken = "tok-" + tag }, Ct))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await buyer.Client.PutAsJsonAsync("/api/v1/me/devices/current", new { deviceId = "web-" + tag, platform = "Web" }, Ct))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var admin = await factory.AdminClientAsync("OrdersManager");

        var details = await GetOkAsync(admin, $"/api/v1/admin/customers/{buyer.CustomerId}");

        details.GetProperty("id").GetGuid().ShouldBe(buyer.CustomerId);
        details.GetProperty("fullName").GetString().ShouldBe("منى " + tag);
        details.GetProperty("phone").GetString().ShouldBe(IdentityTestHelpers.ToE164(buyer.Session.Phone));
        details.GetProperty("email").GetString().ShouldBe("mona@example.com");
        details.GetProperty("status").GetString().ShouldBe("Active");
        details.GetProperty("blockedReason").ValueKind.ShouldBe(JsonValueKind.Null);
        details.GetProperty("signupChannel").GetString().ShouldBe("App");
        details.GetProperty("deletionRequestedAt").ValueKind.ShouldBe(JsonValueKind.Null);
        details.GetProperty("firstDeliveredOrderAt").ValueKind.ShouldBe(JsonValueKind.Null);
        var addresses = details.GetProperty("addresses").EnumerateArray().ToList();
        addresses.Select(a => a.GetProperty("label").GetString()).ShouldBe(["البيت", "الشغل"]);
        var home = addresses[0];
        home.GetProperty("isDefault").GetBoolean().ShouldBeTrue();
        home.GetProperty("street").GetString().ShouldBe("شارع عباس العقاد");
        home.GetProperty("building").GetString().ShouldBe("12");
        home.GetProperty("landmark").GetString().ShouldBe("بجوار المسجد");
        home.GetProperty("latitude").GetDecimal().ShouldBe(30.0561m);
        home.TryGetProperty("createdAt", out _).ShouldBeFalse();
        var stats = details.GetProperty("stats");
        stats.GetProperty("ordersCount").GetInt32().ShouldBe(0);
        stats.GetProperty("deliveredOrdersCount").GetInt32().ShouldBe(0);
        stats.GetProperty("totalSpent").GetInt64().ShouldBe(0);
        stats.GetProperty("lastOrderAt").ValueKind.ShouldBe(JsonValueKind.Null);
        var devices = details.GetProperty("devices");
        devices.GetProperty("count").GetInt32().ShouldBe(3);
        devices.GetProperty("platforms").EnumerateArray().Select(p => p.GetString()).ShouldBe(["Android", "iOS", "Web"]);
    }

    [Fact]
    public async Task Details_WithoutPii_MasksPhoneEmailAndAddresses_AndShowsDeliveredStats()
    {
        var buyer = await factory.NewBuyerAsync("نادية " + Tag());
        (await buyer.Client.PutAsJsonAsync("/api/v1/me", new { fullName = "نادية", email = "n@example.com" }, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var catalog = await factory.SuperAdminClientAsync();
        var variantId = await catalog.NewVariantAsync();
        var order = await buyer.CheckoutAsync(variantId, 2);
        var orderId = order.GetProperty("orderId").GetGuid();
        await catalog.AdvanceAsync(orderId, "Confirmed", "Preparing", "OutForDelivery", "Delivered");
        await factory.DrainOutboxAsync();
        var marketing = await factory.AdminClientAsync("MarketingManager");

        var details = await GetOkAsync(marketing, $"/api/v1/admin/customers/{buyer.CustomerId}");

        details.GetProperty("phone").GetString().ShouldBe(PiiMasking.Mask(IdentityTestHelpers.ToE164(buyer.Session.Phone)));
        details.GetProperty("email").ValueKind.ShouldBe(JsonValueKind.Null);
        var address = details.GetProperty("addresses").EnumerateArray().ShouldHaveSingleItem();
        address.GetProperty("label").GetString().ShouldBe("البيت");
        address.GetProperty("governorate").GetString().ShouldBe("القاهرة");
        address.GetProperty("cityArea").GetString().ShouldBe("مدينة نصر");
        foreach (var hidden in new[] { "street", "building", "floor", "apartment", "landmark", "latitude", "longitude" })
        {
            address.GetProperty(hidden).ValueKind.ShouldBe(JsonValueKind.Null, hidden);
        }

        var stats = details.GetProperty("stats");
        stats.GetProperty("ordersCount").GetInt32().ShouldBe(1);
        stats.GetProperty("deliveredOrdersCount").GetInt32().ShouldBe(1);
        stats.GetProperty("totalSpent").GetInt64().ShouldBe(order.GetProperty("total").GetInt64());
        details.GetProperty("firstDeliveredOrderAt").ValueKind.ShouldBe(JsonValueKind.String);
    }

    [Fact]
    public async Task UnknownCustomer_Is404_OnDetailsOrdersBlockAndUnblock()
    {
        var admin = await factory.AdminClientAsync("OrdersManager");
        var id = Guid.CreateVersion7();

        await (await admin.GetAsync($"/api/v1/admin/customers/{id}", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "common.not_found");
        await (await admin.GetAsync($"/api/v1/admin/customers/{id}/orders", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "common.not_found");
        await (await BlockAsync(admin, id)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "common.not_found");
        await (await UnblockAsync(admin, id)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "common.not_found");
    }

    [Fact]
    public async Task CustomerOrders_ReturnsOnlyThatCustomersOrders_NewestFirst_Paged_AndMasked()
    {
        var catalog = await factory.SuperAdminClientAsync();
        var variantId = await catalog.NewVariantAsync();
        var buyer = await factory.NewBuyerAsync();
        var other = await factory.NewBuyerAsync();
        var first = await buyer.CheckoutIdAsync(variantId, 2);
        var second = await buyer.CheckoutIdAsync(variantId, 2);
        await other.CheckoutIdAsync(variantId, 2);
        var admin = await factory.AdminClientAsync("OrdersManager");
        var marketing = await factory.AdminClientAsync("MarketingManager");

        var page = await GetOkAsync(admin, $"/api/v1/admin/customers/{buyer.CustomerId}/orders");
        Items(page).Select(i => i.GetProperty("id").GetGuid()).ShouldBe([second, first]);
        Items(page).ShouldAllBe(i => i.GetProperty("customerId").GetGuid() == buyer.CustomerId);
        Items(page)[0].GetProperty("customerPhone").GetString().ShouldBe(IdentityTestHelpers.ToE164(buyer.Session.Phone));
        page.GetProperty("totalCount").GetInt32().ShouldBe(2);

        var paged = await GetOkAsync(marketing, $"/api/v1/admin/customers/{buyer.CustomerId}/orders?page=2&pageSize=1");
        Items(paged).Select(i => i.GetProperty("id").GetGuid()).ShouldBe([first]);
        Items(paged)[0].GetProperty("customerPhone").GetString()!.ShouldContain("•••");

        Items(await GetOkAsync(admin, $"/api/v1/admin/customers/{(await factory.SignInCompleteCustomerAsync()).CustomerId}/orders")).ShouldBeEmpty();
        var problem = await (await admin.GetAsync($"/api/v1/admin/customers/{buyer.CustomerId}/orders?pageSize=0", Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");
        problem.GetProperty("errors").EnumerateObject().Select(p => p.Name).ShouldBe(["pageSize"]);
    }

    [Fact]
    public async Task Block_SignsTheCustomerOut_AndEveryCustomerCallIs403_Audited_RepeatIsANoOp_ThenUnblock()
    {
        var buyer = await factory.NewBuyerAsync();
        (await buyer.Client.PutAsJsonAsync("/api/v1/me/devices/current", new { deviceId = buyer.Session.DeviceId, platform = "Android", fcmToken = "fcm-block-" + Tag() }, Ct))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var catalog = await factory.SuperAdminClientAsync();
        var orderId = await buyer.CheckoutIdAsync(await catalog.NewVariantAsync(), 2);
        var managerSession = await factory.SignInAdminAsync(await factory.CreateAdminAsync(["OrdersManager"]));
        var admin = factory.Client(managerSession.AccessToken);

        (await BlockAsync(admin, buyer.CustomerId)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await using (var db = factory.CreateDbContext())
        {
            var customer = await db.Customers.Include(c => c.Devices).AsNoTracking().SingleAsync(c => c.Id == buyer.CustomerId, Ct);
            customer.Status.ShouldBe(CustomerStatus.Blocked);
            customer.BlockedReason.ShouldBe("عميل مسيء");
            customer.Devices.ShouldContain(d => d.FcmToken != null); // push tokens are cleared on logout only (06 §2.1, D-053)
            (await db.RefreshTokens.Where(t => t.CustomerId == buyer.CustomerId).ToListAsync(Ct)).ShouldAllBe(t => t.RevokedAt != null);
        }

        await (await buyer.Client.GetAsync("/api/v1/me", Ct)).ShouldBeProblemAsync(HttpStatusCode.Forbidden, "customer.blocked");
        await (await buyer.Client.GetAsync("/api/v1/cart", Ct)).ShouldBeProblemAsync(HttpStatusCode.Forbidden, "customer.blocked");
        // Every refresh token was revoked, so the app is signed out at its next refresh (06 §3.4).
        await (await factory.RefreshCustomerAsync(buyer.Session.RefreshToken, buyer.Session.DeviceId)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "auth.refresh_invalid");
        (await catalog.AdminOrderAsync(orderId)).GetProperty("status").GetString().ShouldBe("Pending");
        var audits = await factory.QueryAsync(
            $"SELECT admin_user_id, after::text FROM platform.audit_logs WHERE entity_id = '{buyer.CustomerId}' AND action = 'customer.update'",
            r => (Admin: r.GetGuid(0), After: r.GetString(1)));
        audits.ShouldHaveSingleItem().Admin.ShouldBe(managerSession.Account.Id);
        audits[0].After.ShouldContain("Blocked");

        // Repeat → 204 no-op: reason and audit trail unchanged.
        (await BlockAsync(admin, buyer.CustomerId, "سبب آخر")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await GetOkAsync(admin, $"/api/v1/admin/customers/{buyer.CustomerId}")).GetProperty("blockedReason").GetString().ShouldBe("عميل مسيء");
        (await factory.QueryAsync($"SELECT count(*) FROM platform.audit_logs WHERE entity_id = '{buyer.CustomerId}'", r => r.GetInt64(0))).Single().ShouldBe(1);

        // Unblock → Active, reason cleared; the (still valid) access token works again; a second unblock is a no-op.
        (await UnblockAsync(admin, buyer.CustomerId)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var details = await GetOkAsync(admin, $"/api/v1/admin/customers/{buyer.CustomerId}");
        details.GetProperty("status").GetString().ShouldBe("Active");
        details.GetProperty("blockedReason").ValueKind.ShouldBe(JsonValueKind.Null);
        (await buyer.Client.GetAsync("/api/v1/me", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await UnblockAsync(admin, buyer.CustomerId)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await factory.QueryAsync($"SELECT count(*) FROM platform.audit_logs WHERE entity_id = '{buyer.CustomerId}' AND action = 'customer.update'", r => r.GetInt64(0)))
            .Single().ShouldBe(2);
    }

    [Theory]
    [InlineData(CustomerStatus.PendingDeletion)]
    [InlineData(CustomerStatus.Deleted)]
    public async Task BlockOrUnblock_OfAPendingDeletionOrDeletedCustomer_Is409_AndChangesNothing(CustomerStatus status)
    {
        var customer = await factory.SignInCompleteCustomerAsync();
        await factory.SetCustomerStatusAsync(customer.CustomerId, status, DateTimeOffset.UtcNow);
        var admin = await factory.SuperAdminClientAsync();

        var block = await (await BlockAsync(admin, customer.CustomerId)).ShouldBeProblemAsync(HttpStatusCode.Conflict, "customer.status_transition_invalid");
        block.GetProperty("title").GetString().ShouldBe("لا يمكن تغيير حالة هذا العميل");
        await (await UnblockAsync(admin, customer.CustomerId)).ShouldBeProblemAsync(HttpStatusCode.Conflict, "customer.status_transition_invalid");

        await using var db = factory.CreateDbContext();
        var row = await db.Customers.AsNoTracking().SingleAsync(c => c.Id == customer.CustomerId, Ct);
        row.Status.ShouldBe(status);
        row.BlockedReason.ShouldBeNull();
        (await db.RefreshTokens.Where(t => t.CustomerId == customer.CustomerId).ToListAsync(Ct)).ShouldAllBe(t => t.RevokedAt == null);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Block_WithoutAReason_Is400(string? reason)
    {
        var customer = await factory.SignInCompleteCustomerAsync();
        var admin = await factory.SuperAdminClientAsync();

        var problem = await (await BlockAsync(admin, customer.CustomerId, reason)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");

        problem.GetProperty("errors").EnumerateObject().Select(p => p.Name).ShouldBe(["reason"]);
    }

    [Fact]
    public async Task Block_ReasonOf201Characters_Is400_And200IsAccepted()
    {
        var customer = await factory.SignInCompleteCustomerAsync();
        var admin = await factory.SuperAdminClientAsync();

        var problem = await (await BlockAsync(admin, customer.CustomerId, new string('س', 201))).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");
        problem.GetProperty("errors").EnumerateObject().Select(p => p.Name).ShouldBe(["reason"]);
        (await factory.QueryAsync($"SELECT status FROM identity.customers WHERE id = '{customer.CustomerId}'", r => r.GetString(0))).Single().ShouldBe("Active");

        (await BlockAsync(admin, customer.CustomerId, new string('س', 200))).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task BlockedCustomer_CannotSignInAgain()
    {
        var customer = await factory.SignInCompleteCustomerAsync();
        var admin = await factory.SuperAdminClientAsync();
        (await BlockAsync(admin, customer.CustomerId)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        using var travel = factory.Clock.Travel(TimeSpan.FromSeconds(61));
        var challenge = await factory.RequestOtpAsync(customer.Phone);
        var code = factory.Sms.LastCodeFor(IdentityTestHelpers.ToE164(customer.Phone));
        var verify = await factory.VerifyOtpAsync(challenge.GetProperty("challengeId").GetGuid(), code, customer.DeviceId);

        await verify.ShouldBeProblemAsync(HttpStatusCode.Forbidden, "customer.blocked");
    }
}
