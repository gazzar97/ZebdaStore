using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Domain.Identity;
using Zebda.Domain.Ordering;

namespace Zebda.Api.IntegrationTests.Ordering;

/// <summary>P4 AC 3–6: <c>POST /orders</c> happy path, check order, validation/auth and idempotency.</summary>
[Collection(ApiCollection.Name)]
public partial class PlaceOrderTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<(int Orders, int Movements, int Redemptions, int Outbox)> CountsAsync(Guid customerId, Guid variantId) =>
        (
            (await factory.QueryAsync($"SELECT count(*) FROM ordering.orders WHERE customer_id = '{customerId}'", r => r.GetInt64(0))).Single() is var o ? (int)o : 0,
            (await factory.QueryAsync($"SELECT count(*) FROM catalog.stock_movements WHERE variant_id = '{variantId}' AND reason = 'OrderPlaced'", r => r.GetInt64(0))).Single() is var m ? (int)m : 0,
            (await factory.QueryAsync($"SELECT count(*) FROM pricing.promo_code_redemptions WHERE customer_id = '{customerId}'", r => r.GetInt64(0))).Single() is var p ? (int)p : 0,
            (await factory.QueryAsync($"SELECT count(*) FROM platform.outbox_messages WHERE type LIKE '%OrderPlaced' AND payload::text LIKE '%{customerId}%'", r => r.GetInt64(0))).Single() is var x ? (int)x : 0);

    [Fact]
    public async Task HappyPath_PlacesTheOrder_WithEverySnapshot_AndAllSideEffects()
    {
        var admin = await factory.SuperAdminClientAsync();
        var categoryId = await admin.CreateCategoryIdAsync(CatalogTestHelpers.Unique("ألبان"));
        var (_, variantId) = await admin.PublishProductAsync(categoryId, CatalogTestHelpers.Unique("لبن"), price: 10_000, salePrice: 9_000, stock: 10);
        await admin.LivePromotionAsync(PricingTestHelpers.PromotionBody(scope: "Category", targetIds: [categoryId], value: 1000));
        var code = await admin.LivePromoCodeAsync(PricingTestHelpers.PromoCodeBody(value: 1000));
        var buyer = await factory.NewBuyerAsync("منى أحمد");
        await buyer.Client.SetItemOkAsync(variantId, 3);
        var quote = await buyer.Client.QuoteAsync(code);
        quote.GetProperty("promoCode").GetProperty("status").GetString().ShouldBe("Applied");

        var response = await buyer.PlaceOrderAsync(quote.Long("total"), " " + code.ToLowerInvariant() + " ", notes: "  الدور التالت  ");

        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync(Ct));
        var body = await response.JsonAsync();
        var orderId = body.GetProperty("orderId").GetGuid();
        OrderNumberPattern().IsMatch(body.GetProperty("orderNumber").GetString()!).ShouldBeTrue();
        body.GetProperty("status").GetString().ShouldBe("Pending");
        body.Long("total").ShouldBe(quote.Long("total"));
        response.Headers.Location!.ToString().ShouldBe($"/api/v1/orders/{orderId}");

        await using var db = factory.CreateDbContext();
        var order = await db.Orders.Include(o => o.Items).Include(o => o.Discounts).Include(o => o.History).SingleAsync(o => o.Id == orderId, Ct);
        order.Subtotal.ShouldBe(quote.Long("subtotal"));
        order.DiscountTotal.ShouldBe(quote.Long("discountTotal"));
        order.DeliveryFee.ShouldBe(quote.Long("deliveryFee"));
        order.CreditApplied.ShouldBe(0);
        order.Total.ShouldBe(quote.Long("total"));
        order.PromoCode.ShouldBe(code);
        order.Notes.ShouldBe("الدور التالت");
        order.CustomerName.ShouldBe("منى أحمد");
        order.CustomerPhone.ShouldBe(IdentityTestHelpers.ToE164(buyer.Session.Phone));
        order.DeliveryAddress.Label.ShouldBe("البيت");
        order.DeliveryAddress.Landmark.ShouldBe("بجوار المسجد");
        order.DeliveryAddress.LatitudeMicrodegrees.ShouldBe(30_056_100);
        var item = order.Items.ShouldHaveSingleItem();
        item.VariantId.ShouldBe(variantId);
        item.Sku.ShouldNotBeNullOrWhiteSpace();
        item.UnitPrice.ShouldBe(10_000);
        item.UnitSalePrice.ShouldBe(9_000);
        item.Quantity.ShouldBe(3);
        item.LineSubtotal.ShouldBe(27_000);
        item.LineDiscount.ShouldBe(order.DiscountTotal);
        order.Discounts.OrderBy(d => d.Position).Select(d => (d.Source, d.Amount)).ShouldBe(
            quote.GetProperty("discounts").EnumerateArray().Select(d => (Enum.Parse<OrderDiscountSource>(d.GetProperty("source").GetString()!), d.Long("amount"))));
        var history = order.History.ShouldHaveSingleItem();
        history.FromStatus.ShouldBeNull();
        history.ToStatus.ShouldBe(OrderStatus.Pending);
        history.ActorType.ShouldBe(OrderActorType.Customer);
        history.ActorId.ShouldBe(buyer.CustomerId);

        (await factory.StockAsync(variantId)).ShouldBe(7);
        (await factory.QueryAsync(
                $"SELECT delta, reference_id FROM catalog.stock_movements WHERE variant_id = '{variantId}' AND reason = 'OrderPlaced'",
                r => (r.GetInt32(0), r.GetGuid(1))))
            .ShouldBe([(-3, orderId)]);
        (await factory.QueryAsync(
                $"SELECT r.amount, r.status, c.times_redeemed FROM pricing.promo_code_redemptions r JOIN pricing.promo_codes c ON c.id = r.promo_code_id WHERE r.order_id = '{orderId}'",
                r => (r.GetInt64(0), r.GetString(1), r.GetInt32(2))))
            .ShouldBe([(quote.GetProperty("discounts").EnumerateArray().Single(d => d.GetProperty("source").GetString() == "PromoCode").Long("amount"), "Applied", 1)]);
        (await CountsAsync(buyer.CustomerId, variantId)).Outbox.ShouldBe(1);
        static (string, string, long)[] Discounts(System.Text.Json.JsonElement json) =>
            json.GetProperty("discounts").EnumerateArray().Select(d => (d.GetProperty("source").GetString()!, d.GetProperty("label").GetString()!, d.Long("amount"))).ToArray();
        Discounts(await buyer.Client.CustomerOrderAsync(orderId)).ShouldBe(Discounts(quote));
        Discounts(await admin.AdminOrderAsync(orderId)).ShouldBe(Discounts(quote));
        (await buyer.Client.GetCartAsync()).GetProperty("lines").GetArrayLength().ShouldBe(0);
    }

    /// <summary>P5 B2b AC 6: every line keeps its own part of the promotion and of the code.</summary>
    [Fact]
    public async Task LineDiscounts_AreStoredPerLine()
    {
        var admin = await factory.SuperAdminClientAsync();
        var categoryId = await admin.CreateCategoryIdAsync(CatalogTestHelpers.Unique("ألبان"));
        var outside = await admin.NewVariantAsync(price: 3_333);
        var (_, onSale) = await admin.PublishProductAsync(categoryId, CatalogTestHelpers.Unique("لبن"), price: 10_000, salePrice: 9_000, stock: 10);
        var (_, plain) = await admin.PublishProductAsync(categoryId, CatalogTestHelpers.Unique("جبنة"), price: 7_777, stock: 10);
        await admin.LivePromotionAsync(PricingTestHelpers.PromotionBody(scope: "Category", targetIds: [categoryId], value: 1000));
        var code = await admin.LivePromoCodeAsync(PricingTestHelpers.PromoCodeBody(value: 1000));
        var buyer = await factory.NewBuyerAsync();
        await buyer.Client.SetItemOkAsync(outside, 2);
        await buyer.Client.SetItemOkAsync(onSale, 3);
        await buyer.Client.SetItemOkAsync(plain, 1);
        var quote = await buyer.Client.QuoteAsync(code);

        var response = await buyer.PlaceOrderAsync(quote.Long("total"), code);

        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync(Ct));
        var orderId = (await response.JsonAsync()).GetProperty("orderId").GetGuid();
        await using var db = factory.CreateDbContext();
        var order = await db.Orders.Include(o => o.Items).SingleAsync(o => o.Id == orderId, Ct);

        // Code only: 667 of 6,666. Promotion and code: 2,700 + 2,430 of 27,000 and 778 + 700 of 7,777.
        order.Items.OrderBy(i => i.Position).Select(i => (i.VariantId, i.LineDiscount)).ShouldBe([(outside, 667L), (onSale, 5_130L), (plain, 1_478L)]);
        order.DiscountTotal.ShouldBe(7_275);
    }

    [Fact]
    public async Task EmptyCart_Is409_WithoutQuote()
    {
        var buyer = await factory.NewBuyerAsync();

        var problem = await (await buyer.PlaceOrderAsync(0)).ShouldBeProblemAsync(HttpStatusCode.Conflict, "checkout.cart_empty");

        problem.TryGetProperty("quote", out _).ShouldBeFalse();
    }

    [Fact]
    public async Task LineWithAnIssue_Is409CartHasIssues_WithTheQuote_AndNothingIsWritten()
    {
        var admin = await factory.SuperAdminClientAsync();
        var variantId = await admin.NewVariantAsync(stock: 3);
        var buyer = await factory.NewBuyerAsync();
        await buyer.Client.SetItemOkAsync(variantId, 3);
        var total = (await buyer.Client.QuoteAsync()).Long("total");
        (await admin.AdjustStockAsync(variantId, -2, "Damaged")).StatusCode.ShouldBe(HttpStatusCode.OK);

        var problem = await (await buyer.PlaceOrderAsync(total)).ShouldBeProblemAsync(HttpStatusCode.Conflict, "checkout.cart_has_issues");

        problem.GetProperty("quote").GetProperty("lines")[0].GetProperty("issue").GetProperty("code").GetString().ShouldBe("cart.item_out_of_stock");
        (await CountsAsync(buyer.CustomerId, variantId)).ShouldBe((0, 0, 0, 0));
        (await factory.StockAsync(variantId)).ShouldBe(1);
        (await buyer.Client.GetCartAsync()).GetProperty("lines").GetArrayLength().ShouldBe(1);
    }

    [Fact]
    public async Task PromoProblems_Are422_WithQuote_AndABlankCodeIsNone()
    {
        var admin = await factory.SuperAdminClientAsync();
        var variantId = await admin.NewVariantAsync();
        var buyer = await factory.NewBuyerAsync();
        await buyer.Client.SetItemOkAsync(variantId, 2);
        var total = (await buyer.Client.QuoteAsync()).Long("total");

        var invalid = await (await buyer.PlaceOrderAsync(total, "NOPE" + Random.Shared.Next(1000, 9999))).ShouldBeProblemAsync(HttpStatusCode.UnprocessableEntity, "pricing.promo_invalid");
        invalid.GetProperty("quote").GetProperty("promoCode").GetProperty("status").GetString().ShouldBe("Invalid");

        var minimum = await admin.LivePromoCodeAsync(PricingTestHelpers.PromoCodeBody(minSubtotal: 10_000_000));
        await (await buyer.PlaceOrderAsync(total, minimum)).ShouldBeProblemAsync(HttpStatusCode.UnprocessableEntity, "pricing.promo_not_applicable");

        var used = await admin.LivePromoCodeAsync(PricingTestHelpers.PromoCodeBody(usageLimitTotal: 1));
        await factory.ExecuteAsync($"UPDATE pricing.promo_codes SET times_redeemed = 1 WHERE code = '{used}'");
        await (await buyer.PlaceOrderAsync(total, used)).ShouldBeProblemAsync(HttpStatusCode.UnprocessableEntity, "pricing.promo_limit_reached");

        var categoryId = await admin.CreateCategoryIdAsync();
        var (_, other) = await admin.PublishProductAsync(categoryId, price: 10_000);
        await admin.LivePromotionAsync(PricingTestHelpers.PromotionBody(scope: "Category", targetIds: [categoryId], isStackable: false));
        var lonely = await admin.LivePromoCodeAsync(PricingTestHelpers.PromoCodeBody(isStackable: false));
        var second = await factory.NewBuyerAsync();
        await second.Client.SetItemOkAsync(other, 2);
        var otherTotal = (await second.Client.QuoteAsync()).Long("total");
        await (await second.PlaceOrderAsync(otherTotal, lonely)).ShouldBeProblemAsync(HttpStatusCode.UnprocessableEntity, "pricing.promo_not_combinable");

        (await buyer.PlaceOrderAsync(total, "   ")).StatusCode.ShouldBe(HttpStatusCode.Created);
        (await CountsAsync(buyer.CustomerId, variantId)).Redemptions.ShouldBe(0);
    }

    [Fact]
    public async Task BelowMinimum_AndPriceChanged_Are409_AndOnlyTheFirstProblemIsReturned()
    {
        var admin = await factory.SuperAdminClientAsync();
        var cheap = await admin.NewVariantAsync(price: 1_000);
        var buyer = await factory.NewBuyerAsync();
        await buyer.Client.SetItemOkAsync(cheap, 1);
        var cheapTotal = (await buyer.Client.QuoteAsync()).Long("total");

        // Below the minimum and a wrong expected total: the minimum (earlier in 06 §1.1) wins.
        await (await buyer.PlaceOrderAsync(cheapTotal + 1)).ShouldBeProblemAsync(HttpStatusCode.Conflict, "checkout.below_minimum_order");

        await buyer.Client.SetItemOkAsync(cheap, 30);
        var total = (await buyer.Client.QuoteAsync()).Long("total");
        var changed = await (await buyer.PlaceOrderAsync(total - 1)).ShouldBeProblemAsync(HttpStatusCode.Conflict, "checkout.price_changed");
        changed.GetProperty("quote").Long("total").ShouldBe(total);
        (await CountsAsync(buyer.CustomerId, cheap)).ShouldBe((0, 0, 0, 0));
    }

    [Fact]
    public async Task Validation_IsFieldErrors()
    {
        var other = await factory.NewBuyerAsync();
        var buyer = await factory.NewBuyerAsync();

        var foreign = await (await buyer.PlaceOrderAsync(1, addressId: other.AddressId)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");
        foreign.GetProperty("errors").EnumerateObject().Select(p => p.Name).ShouldBe(["addressId"]);
        var unknown = await (await buyer.PlaceOrderAsync(1, addressId: Guid.CreateVersion7())).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");
        unknown.GetProperty("errors").EnumerateObject().Select(p => p.Name).ShouldBe(["addressId"]);

        var fields = await (await buyer.Client.PlaceOrderAsync(null, -1, notes: new string('x', 301))).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");
        fields.GetProperty("errors").EnumerateObject().Select(p => p.Name).ShouldBe(["addressId", "notes", "expectedTotal"], ignoreOrder: true);
        var missing = await (await buyer.PlaceOrderAsync(null)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");
        missing.GetProperty("errors").EnumerateObject().Select(p => p.Name).ShouldBe(["expectedTotal"]);
    }

    [Fact]
    public async Task AuthAndKey_AreChecked()
    {
        var buyer = await factory.NewBuyerAsync();
        var noKey = new HttpRequestMessage(HttpMethod.Post, "/api/v1/orders") { Content = System.Net.Http.Json.JsonContent.Create(new { addressId = buyer.AddressId, expectedTotal = 1 }) };
        await (await buyer.Client.SendAsync(noKey, Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.idempotency_key_missing");
        var badKey = new HttpRequestMessage(HttpMethod.Post, "/api/v1/orders") { Content = System.Net.Http.Json.JsonContent.Create(new { addressId = buyer.AddressId, expectedTotal = 1 }) };
        badKey.Headers.Add("Idempotency-Key", "not-a-uuid");
        await (await buyer.Client.SendAsync(badKey, Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.idempotency_key_missing");

        await (await factory.Client().PlaceOrderAsync(buyer.AddressId, 1)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "common.unauthorized");
        var admin = await factory.SuperAdminClientAsync();
        await (await admin.PlaceOrderAsync(buyer.AddressId, 1)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "common.unauthorized");

        var incomplete = await factory.SignInCustomerAsync();
        await (await factory.Client(incomplete.AccessToken).PlaceOrderAsync(Guid.CreateVersion7(), 1)).ShouldBeProblemAsync(HttpStatusCode.Forbidden, "profile.incomplete");

        await factory.SetCustomerStatusAsync(buyer.CustomerId, CustomerStatus.Blocked);
        await (await buyer.PlaceOrderAsync(1)).ShouldBeProblemAsync(HttpStatusCode.Forbidden, "customer.blocked");
    }

    [Fact]
    public async Task SameKey_ReplaysSuccessAndFailure_DifferentBodyIsReused()
    {
        var admin = await factory.SuperAdminClientAsync();
        var variantId = await admin.NewVariantAsync();
        var buyer = await factory.NewBuyerAsync();
        await buyer.Client.SetItemOkAsync(variantId, 2);
        var total = (await buyer.Client.QuoteAsync()).Long("total");

        var failedKey = Guid.NewGuid();
        await (await buyer.PlaceOrderAsync(total + 5, key: failedKey)).ShouldBeProblemAsync(HttpStatusCode.Conflict, "checkout.price_changed");
        await (await buyer.PlaceOrderAsync(total + 5, key: failedKey)).ShouldBeProblemAsync(HttpStatusCode.Conflict, "checkout.price_changed");

        var key = Guid.NewGuid();
        var first = await buyer.PlaceOrderAsync(total, key: key);
        first.StatusCode.ShouldBe(HttpStatusCode.Created, await first.Content.ReadAsStringAsync(Ct));
        var replay = await buyer.PlaceOrderAsync(total, key: key);
        replay.StatusCode.ShouldBe(HttpStatusCode.Created);
        var firstBody = await first.JsonAsync();
        var replayBody = await replay.JsonAsync();
        replayBody.GetProperty("orderId").GetGuid().ShouldBe(firstBody.GetProperty("orderId").GetGuid());
        replayBody.GetProperty("orderNumber").GetString().ShouldBe(firstBody.GetProperty("orderNumber").GetString());
        await (await buyer.PlaceOrderAsync(total, notes: "مختلف", key: key)).ShouldBeProblemAsync(HttpStatusCode.UnprocessableEntity, "common.idempotency_key_reused");
        (await CountsAsync(buyer.CustomerId, variantId)).Orders.ShouldBe(1);
    }

    [Fact]
    public async Task OrderUniqueKeyViolation_Is409IdempotencyInProgress()
    {
        var admin = await factory.SuperAdminClientAsync();
        var variantId = await admin.NewVariantAsync();
        var buyer = await factory.NewBuyerAsync();
        var key = Guid.NewGuid();
        var orderId = await buyer.CheckoutIdAsync(variantId, 2);
        // The order already carries this key (as after a D-047 takeover): a new request with it must not create a second order.
        await factory.ExecuteAsync($"UPDATE ordering.orders SET idempotency_key = '{key}' WHERE id = '{orderId}'");
        await buyer.Client.SetItemOkAsync(variantId, 2);
        var total = (await buyer.Client.QuoteAsync()).Long("total");

        await (await buyer.PlaceOrderAsync(total, key: key)).ShouldBeProblemAsync(HttpStatusCode.Conflict, "common.idempotency_in_progress");

        (await CountsAsync(buyer.CustomerId, variantId)).Orders.ShouldBe(1);
        (await factory.StockAsync(variantId)).ShouldBe(48);
        (await buyer.Client.GetCartAsync()).GetProperty("lines").GetArrayLength().ShouldBe(1);
    }

    [Fact]
    public async Task TakenOverKey_WhoseOrderExists_Is409InProgress_NotCartEmpty()
    {
        var admin = await factory.SuperAdminClientAsync();
        var variantId = await admin.NewVariantAsync();
        var buyer = await factory.NewBuyerAsync();
        await buyer.Client.SetItemOkAsync(variantId, 2);
        var total = (await buyer.Client.QuoteAsync()).Long("total");
        var key = Guid.NewGuid();
        (await buyer.PlaceOrderAsync(total, key: key)).StatusCode.ShouldBe(HttpStatusCode.Created);
        // The idempotency row is gone (purged or taken over as stale, D-047); the order with key K and the empty cart remain.
        await factory.ExecuteAsync($"DELETE FROM platform.idempotency_keys WHERE key = '{key}'");

        var problem = await (await buyer.PlaceOrderAsync(total, key: key)).ShouldBeProblemAsync(HttpStatusCode.Conflict, "common.idempotency_in_progress");

        problem.TryGetProperty("quote", out _).ShouldBeFalse();
        (await CountsAsync(buyer.CustomerId, variantId)).Orders.ShouldBe(1);
        (await factory.StockAsync(variantId)).ShouldBe(48);
    }

    [GeneratedRegex(@"^ZB-\d{6,}$")]
    private static partial Regex OrderNumberPattern();
}
