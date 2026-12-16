using System.Net;
using System.Net.Http.Json;
using Zebda.Api.IntegrationTests.Infrastructure;

namespace Zebda.Api.IntegrationTests.Ordering;

/// <summary>P4 AC 7–8: the customer's orders, details from snapshots, and customer cancel.</summary>
[Collection(ApiCollection.Name)]
public class CustomerOrdersTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task List_IsOwnOrdersNewestFirst_WithStatusFilterAndPaging()
    {
        var admin = await factory.SuperAdminClientAsync();
        var variantId = await admin.NewVariantAsync();
        var buyer = await factory.NewBuyerAsync();
        var other = await factory.NewBuyerAsync();
        await other.CheckoutIdAsync(variantId, 2);
        var first = await buyer.CheckoutIdAsync(variantId, 2);
        var second = await buyer.CheckoutIdAsync(variantId, 3);
        (await buyer.Client.CustomerCancelAsync(first)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var all = await (await buyer.Client.GetAsync("/api/v1/orders", Ct)).JsonAsync();
        all.GetProperty("totalCount").GetInt32().ShouldBe(2);
        all.GetProperty("items").EnumerateArray().Select(o => o.GetProperty("id").GetGuid()).ShouldBe([second, first]);
        var top = all.GetProperty("items")[0];
        top.GetProperty("itemCount").GetInt32().ShouldBe(1);
        top.GetProperty("status").GetString().ShouldBe("Pending");
        top.TryGetProperty("imageUrl", out _).ShouldBeTrue();

        var cancelled = await (await buyer.Client.GetAsync("/api/v1/orders?status=cancelled", Ct)).JsonAsync();
        cancelled.GetProperty("items").EnumerateArray().Select(o => o.GetProperty("id").GetGuid()).ShouldBe([first]);
        var paged = await (await buyer.Client.GetAsync("/api/v1/orders?page=2&pageSize=1", Ct)).JsonAsync();
        paged.GetProperty("items").EnumerateArray().Select(o => o.GetProperty("id").GetGuid()).ShouldBe([first]);

        var invalid = await (await buyer.Client.GetAsync("/api/v1/orders?status=7&pageSize=0", Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");
        invalid.GetProperty("errors").EnumerateObject().Select(p => p.Name).ShouldBe(["status", "pageSize"], ignoreOrder: true);
    }

    [Fact]
    public async Task Details_ComeFromSnapshots_WithoutCoordinatesOrActors()
    {
        var admin = await factory.SuperAdminClientAsync();
        var categoryId = await admin.CreateCategoryIdAsync();
        var (productId, variantId) = await admin.PublishProductAsync(categoryId, "حليب كامل الدسم", price: 10_000);
        var buyer = await factory.NewBuyerAsync();
        var orderId = await buyer.CheckoutIdAsync(variantId, 2);
        await factory.ExecuteAsync($"UPDATE catalog.products SET name = 'اسم جديد' WHERE id = '{productId}'");
        (await buyer.Client.PutAsJsonAsync($"/api/v1/me/addresses/{buyer.AddressId}", OrderingTestHelpers.AddressBody("الشغل"), Ct)).IsSuccessStatusCode.ShouldBeTrue();

        var details = await buyer.Client.CustomerOrderAsync(orderId);

        details.GetProperty("items")[0].GetProperty("productName").GetString().ShouldBe("حليب كامل الدسم");
        details.GetProperty("items")[0].GetProperty("quantity").GetInt32().ShouldBe(2);
        var address = details.GetProperty("deliveryAddress");
        address.GetProperty("label").GetString().ShouldBe("البيت");
        address.TryGetProperty("latitude", out _).ShouldBeFalse();
        address.TryGetProperty("id", out _).ShouldBeFalse();
        var timeline = details.GetProperty("timeline").EnumerateArray().ToList();
        timeline.Select(t => t.GetProperty("status").GetString()).ShouldBe(["Pending"]);
        timeline[0].EnumerateObject().Select(p => p.Name).ShouldBe(["status", "at"], ignoreOrder: true);
        details.GetProperty("canCancel").GetBoolean().ShouldBeTrue();
        details.GetProperty("cancellationReason").ValueKind.ShouldBe(System.Text.Json.JsonValueKind.Null);

        await (await (await factory.NewBuyerAsync()).Client.GetAsync($"/api/v1/orders/{orderId}", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "common.not_found");
        await (await buyer.Client.GetAsync($"/api/v1/orders/{Guid.CreateVersion7()}", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "common.not_found");
    }

    [Fact]
    public async Task CancellationReason_IsShownOnlyForTheCustomersOwnCancellation()
    {
        var admin = await factory.SuperAdminClientAsync();
        var variantId = await admin.NewVariantAsync();
        var buyer = await factory.NewBuyerAsync();
        var own = await buyer.CheckoutIdAsync(variantId, 2);
        var byAdmin = await buyer.CheckoutIdAsync(variantId, 2);

        (await buyer.Client.CustomerCancelAsync(own, "  طلبت بالغلط  ")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await admin.AdminCancelAsync(byAdmin, "سبب داخلي")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var ownDetails = await buyer.Client.CustomerOrderAsync(own);
        ownDetails.GetProperty("cancellationReason").GetString().ShouldBe("طلبت بالغلط");
        ownDetails.GetProperty("canCancel").GetBoolean().ShouldBeFalse();
        (await buyer.Client.CustomerOrderAsync(byAdmin)).GetProperty("cancellationReason").ValueKind.ShouldBe(System.Text.Json.JsonValueKind.Null);
    }

    [Fact]
    public async Task Cancel_FromPendingAndConfirmed_WritesOnce_LaterStatusesAre409()
    {
        var admin = await factory.SuperAdminClientAsync();
        var variantId = await admin.NewVariantAsync();
        var buyer = await factory.NewBuyerAsync();
        var pending = await buyer.CheckoutIdAsync(variantId, 2);
        var confirmed = await buyer.CheckoutIdAsync(variantId, 3);
        await admin.AdvanceAsync(confirmed, "Confirmed");

        (await buyer.Client.CustomerCancelAsync(pending)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await buyer.Client.CustomerCancelAsync(confirmed)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await factory.QueryAsync(
                $"SELECT status, cancelled_at IS NOT NULL, cancellation_reason FROM ordering.orders WHERE id = '{pending}'",
                r => (r.GetString(0), r.GetBoolean(1), r.GetString(2))))
            .ShouldBe([("Cancelled", true, "غيرت رأيي")]);
        var history = await factory.QueryAsync($"SELECT actor_type FROM ordering.order_status_history WHERE order_id = '{pending}' ORDER BY created_at, id", r => r.GetString(0));
        history.ShouldBe(["Customer", "Customer"]);
        var outbox = await factory.QueryAsync($"SELECT type, payload::text FROM platform.outbox_messages WHERE payload::text LIKE '%{pending}%' ORDER BY occurred_at, id", r => (r.GetString(0), r.GetString(1)));
        outbox.Select(o => o.Item1[(o.Item1.LastIndexOf('.') + 1)..]).ShouldBe(["OrderPlaced", "OrderStatusChanged", "OrderCancelled"]);
        outbox.Last().Item2.ShouldContain(variantId.ToString());

        (await buyer.Client.CustomerCancelAsync(pending)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await factory.QueryAsync($"SELECT count(*) FROM ordering.order_status_history WHERE order_id = '{pending}'", r => r.GetInt64(0))).Single().ShouldBe(2);

        var preparing = await buyer.CheckoutIdAsync(variantId, 3);
        await admin.AdvanceAsync(preparing, "Confirmed", "Preparing");
        await (await buyer.Client.CustomerCancelAsync(preparing)).ShouldBeProblemAsync(HttpStatusCode.Conflict, "order.cannot_cancel");
        await admin.AdvanceAsync(preparing, "OutForDelivery");
        await (await buyer.Client.CustomerCancelAsync(preparing)).ShouldBeProblemAsync(HttpStatusCode.Conflict, "order.cannot_cancel");
        await admin.AdvanceAsync(preparing, "Delivered");
        await (await buyer.Client.CustomerCancelAsync(preparing)).ShouldBeProblemAsync(HttpStatusCode.Conflict, "order.cannot_cancel");
        (await admin.AdminReturnAsync(preparing)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await (await buyer.Client.CustomerCancelAsync(preparing)).ShouldBeProblemAsync(HttpStatusCode.Conflict, "order.cannot_cancel");

        var reasonless = await buyer.CheckoutIdAsync(variantId, 3);
        (await (await buyer.Client.CustomerCancelAsync(reasonless, "  ")).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed"))
            .GetProperty("errors").EnumerateObject().Select(p => p.Name).ShouldBe(["reason"]);
        await (await buyer.Client.CustomerCancelAsync(reasonless, new string('x', 301))).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");
        await (await (await factory.NewBuyerAsync()).Client.CustomerCancelAsync(reasonless)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "common.not_found");
    }
}
