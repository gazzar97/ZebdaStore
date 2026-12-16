using System.Net;
using System.Text.Json;
using Zebda.Api.IntegrationTests.Infrastructure;

namespace Zebda.Api.IntegrationTests.Ordering;

/// <summary>P4 AC 9 and 14: admin transitions, list filters, details, masking and permission-based actions.</summary>
[Collection(ApiCollection.Name)]
public class AdminOrdersTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string[] Names(JsonElement array) => array.EnumerateArray().Select(e => e.GetString()!).ToArray();

    [Fact]
    public async Task ForwardSteps_FollowTheStateMachine_WithHistoryAndEvents()
    {
        var session = await factory.SignInSuperAdminAsync();
        var admin = factory.Client(session.AccessToken);
        var variantId = await admin.NewVariantAsync();
        var buyer = await factory.NewBuyerAsync();
        var orderId = await buyer.CheckoutIdAsync(variantId, 2);

        var details = await admin.AdminOrderAsync(orderId);
        Names(details.GetProperty("nextStatuses")).ShouldBe(["Confirmed"]);
        details.GetProperty("canCancel").GetBoolean().ShouldBeTrue();
        details.GetProperty("canReturn").GetBoolean().ShouldBeFalse();

        await (await admin.AdminStatusAsync(orderId, "Preparing")).ShouldBeProblemAsync(HttpStatusCode.Conflict, "order.invalid_transition");
        foreach (var bad in new[] { "Cancelled", "Returned", "Pending", "Shipped", "2" })
        {
            (await (await admin.AdminStatusAsync(orderId, bad)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed"))
                .GetProperty("errors").EnumerateObject().Select(p => p.Name).ShouldBe(["toStatus"]);
        }

        (await admin.AdminStatusAsync(orderId, "Confirmed", "تم الاتصال")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await admin.AdminStatusAsync(orderId, "confirmed")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await admin.AdvanceAsync(orderId, "Preparing", "OutForDelivery");
        await (await admin.AdminStatusAsync(orderId, "Confirmed")).ShouldBeProblemAsync(HttpStatusCode.Conflict, "order.invalid_transition");
        await admin.AdvanceAsync(orderId, "Delivered");

        details = await admin.AdminOrderAsync(orderId);
        details.GetProperty("status").GetString().ShouldBe("Delivered");
        details.GetProperty("confirmedAt").ValueKind.ShouldBe(JsonValueKind.String);
        details.GetProperty("deliveredAt").ValueKind.ShouldBe(JsonValueKind.String);
        Names(details.GetProperty("nextStatuses")).ShouldBeEmpty();
        details.GetProperty("canCancel").GetBoolean().ShouldBeFalse();
        details.GetProperty("canReturn").GetBoolean().ShouldBeTrue();
        var history = details.GetProperty("history").EnumerateArray().ToList();
        history.Select(h => h.GetProperty("toStatus").GetString()).ShouldBe(["Pending", "Confirmed", "Preparing", "OutForDelivery", "Delivered"]);
        history[0].GetProperty("actorType").GetString().ShouldBe("Customer");
        history[0].GetProperty("actorName").GetString().ShouldBe("أحمد علي");
        history[1].GetProperty("actorType").GetString().ShouldBe("Admin");
        history[1].GetProperty("actorName").GetString().ShouldBe("مسؤول تجربة");
        history[1].GetProperty("reason").GetString().ShouldBe("تم الاتصال");
        (await factory.QueryAsync($"SELECT actor_id FROM ordering.order_status_history WHERE order_id = '{orderId}' AND to_status = 'Confirmed'", r => r.GetGuid(0)))
            .ShouldBe([session.Account.Id]);
        var types = await factory.QueryAsync($"SELECT type FROM platform.outbox_messages WHERE payload::text LIKE '%{orderId}%'", r => r.GetString(0));
        types.Count(t => t.EndsWith(".OrderStatusChanged", StringComparison.Ordinal)).ShouldBe(4);
        types.Count(t => t.EndsWith(".OrderDelivered", StringComparison.Ordinal)).ShouldBe(1);

        await (await admin.AdminCancelAsync(orderId)).ShouldBeProblemAsync(HttpStatusCode.Conflict, "order.invalid_transition");
        await (await admin.AdminReturnAsync(orderId, " ")).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");
        (await admin.AdminReturnAsync(orderId)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await admin.AdminReturnAsync(orderId)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await factory.QueryAsync($"SELECT count(*) FROM platform.outbox_messages WHERE type LIKE '%.OrderReturned' AND payload::text LIKE '%{orderId}%'", r => r.GetInt64(0)))
            .Single().ShouldBe(1);
        await (await admin.AdminStatusAsync(Guid.CreateVersion7(), "Confirmed")).ShouldBeProblemAsync(HttpStatusCode.NotFound, "common.not_found");
        await (await admin.GetAsync($"/api/v1/admin/orders/{Guid.CreateVersion7()}", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "common.not_found");
    }

    [Fact]
    public async Task Cancel_FromEveryOpenStatus_ReturnOnlyFromDelivered()
    {
        var admin = await factory.SuperAdminClientAsync();
        var variantId = await admin.NewVariantAsync();
        var buyer = await factory.NewBuyerAsync();
        string[][] paths = [[], ["Confirmed"], ["Confirmed", "Preparing"], ["Confirmed", "Preparing", "OutForDelivery"]];

        foreach (var path in paths)
        {
            var orderId = await buyer.CheckoutIdAsync(variantId, 3);
            await admin.AdvanceAsync(orderId, path);
            await (await admin.AdminReturnAsync(orderId)).ShouldBeProblemAsync(HttpStatusCode.Conflict, "order.invalid_transition");
            await (await admin.AdminCancelAsync(orderId, null)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");
            (await admin.AdminCancelAsync(orderId)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
            (await admin.AdminCancelAsync(orderId)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
            (await factory.QueryAsync($"SELECT count(*) FROM platform.outbox_messages WHERE type LIKE '%.OrderCancelled' AND payload::text LIKE '%{orderId}%'", r => r.GetInt64(0)))
                .Single().ShouldBe(1);
            await (await admin.AdminStatusAsync(orderId, "Confirmed")).ShouldBeProblemAsync(HttpStatusCode.Conflict, "order.invalid_transition");
        }
    }

    [Fact]
    public async Task List_FiltersSearchesAndPages()
    {
        var admin = await factory.SuperAdminClientAsync();
        var variantId = await admin.NewVariantAsync();
        var name = CatalogTestHelpers.Unique("سارة");
        var buyer = await factory.NewBuyerAsync(name);
        var first = await buyer.CheckoutAsync(variantId, 2);
        var second = await buyer.CheckoutAsync(variantId, 3);
        var firstId = first.GetProperty("orderId").GetGuid();
        var secondId = second.GetProperty("orderId").GetGuid();
        await admin.AdvanceAsync(secondId, "Confirmed");

        async Task<Guid[]> IdsAsync(string query)
        {
            var response = await admin.GetAsync("/api/v1/admin/orders?" + query, Ct);
            response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
            return (await response.JsonAsync()).GetProperty("items").EnumerateArray().Select(o => o.GetProperty("id").GetGuid()).ToArray();
        }

        var byCustomer = $"customerId={buyer.CustomerId}";
        (await IdsAsync(byCustomer)).ShouldBe([secondId, firstId]);
        (await IdsAsync(byCustomer + "&status=Pending")).ShouldBe([firstId]);
        (await IdsAsync(byCustomer + "&status=Pending&status=confirmed")).ShouldBe([secondId, firstId]);
        (await IdsAsync(byCustomer + "&isGroup=false")).ShouldBe([secondId, firstId]);
        (await IdsAsync(byCustomer + "&isGroup=true")).ShouldBeEmpty();
        (await IdsAsync(byCustomer + "&page=2&pageSize=1")).ShouldBe([firstId]);

        var number = first.GetProperty("orderNumber").GetString()!;
        (await IdsAsync("q=" + number)).ShouldBe([firstId]);
        (await IdsAsync("q=" + number["ZB-".Length..])).ShouldContain(firstId);
        (await IdsAsync("q=" + buyer.Session.Phone)).ShouldBe([secondId, firstId]);
        (await IdsAsync("q=" + Uri.EscapeDataString(IdentityTestHelpers.ToE164(buyer.Session.Phone)))).ShouldBe([secondId, firstId]);
        (await IdsAsync("q=" + Uri.EscapeDataString(name.Split(' ')[1]))).ShouldBe([secondId, firstId]);

        var placedAt = (await admin.AdminOrderAsync(secondId)).GetProperty("placedAt").GetDateTimeOffset();
        var at = Uri.EscapeDataString(placedAt.ToString("O"));
        (await IdsAsync($"{byCustomer}&from={at}")).ShouldBe([secondId]);
        (await IdsAsync($"{byCustomer}&to={at}")).ShouldBe([firstId]);

        var invalid = await (await admin.GetAsync($"/api/v1/admin/orders?status=Nope&from={at}&to={at}&q={new string('q', 101)}&pageSize=101", Ct))
            .ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");
        invalid.GetProperty("errors").EnumerateObject().Select(p => p.Name).ShouldBe(["status", "to", "q", "pageSize"], ignoreOrder: true);
    }

    [Fact]
    public async Task Masking_AndActions_FollowTheCallersPermissions()
    {
        var variantId = await (await factory.SuperAdminClientAsync()).NewVariantAsync();
        var buyer = await factory.NewBuyerAsync();
        var orderId = await buyer.CheckoutIdAsync(variantId, 2);
        var marketing = await factory.AdminClientAsync("MarketingManager");
        var orders = await factory.AdminClientAsync("OrdersManager");
        var phone = IdentityTestHelpers.ToE164(buyer.Session.Phone);
        var masked = $"+20 {phone.Substring(3, 3)} ••• {phone[^4..]}";

        var limited = await marketing.AdminOrderAsync(orderId);
        limited.GetProperty("customer").GetProperty("phone").GetString().ShouldBe(masked);
        var address = limited.GetProperty("deliveryAddress");
        address.GetProperty("label").GetString().ShouldBe("البيت");
        address.GetProperty("governorate").GetString().ShouldBe("القاهرة");
        foreach (var member in new[] { "street", "building", "floor", "apartment", "landmark", "latitude", "longitude" })
        {
            address.GetProperty(member).ValueKind.ShouldBe(JsonValueKind.Null, member);
        }

        Names(limited.GetProperty("nextStatuses")).ShouldBeEmpty();
        limited.GetProperty("canCancel").GetBoolean().ShouldBeFalse();
        var list = await (await marketing.GetAsync($"/api/v1/admin/orders?customerId={buyer.CustomerId}", Ct)).JsonAsync();
        list.GetProperty("items")[0].GetProperty("customerPhone").GetString().ShouldBe(masked);
        // Phone search works without customers.pii; the result stays masked.
        var searched = await (await marketing.GetAsync($"/api/v1/admin/orders?q={buyer.Session.Phone}", Ct)).JsonAsync();
        searched.GetProperty("items").EnumerateArray().Select(o => o.GetProperty("id").GetGuid()).ShouldBe([orderId]);

        var full = await orders.AdminOrderAsync(orderId);
        full.GetProperty("customer").GetProperty("phone").GetString().ShouldBe(phone);
        full.GetProperty("deliveryAddress").GetProperty("street").GetString().ShouldBe("شارع عباس العقاد");
        full.GetProperty("deliveryAddress").GetProperty("latitude").GetDecimal().ShouldBe(30.0561m);
        Names(full.GetProperty("nextStatuses")).ShouldBe(["Confirmed"]);
        full.GetProperty("canCancel").GetBoolean().ShouldBeTrue();
        full.GetProperty("items")[0].GetProperty("sku").GetString().ShouldNotBeNullOrWhiteSpace();
    }
}
