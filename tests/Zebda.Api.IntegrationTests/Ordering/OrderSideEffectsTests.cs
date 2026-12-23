using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Application.Ordering.Contracts;
using Zebda.Domain.Ordering;
using Zebda.Infrastructure.Identity.Jobs;

namespace Zebda.Api.IntegrationTests.Ordering;

/// <summary>P4 AC 10–13 through the real outbox dispatcher: stock and promo restore, first delivery, new-customer codes, deletion blocker, anonymisation.</summary>
[Collection(ApiCollection.Name)]
public class OrderSideEffectsTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<List<(string Reason, int Delta, Guid? Admin)>> MovementsAsync(Guid orderId) =>
        await factory.QueryAsync(
            $"SELECT reason, delta, admin_user_id FROM catalog.stock_movements WHERE reference_id = '{orderId}' ORDER BY created_at, id",
            r => (r.GetString(0), r.GetInt32(1), r.IsDBNull(2) ? (Guid?)null : r.GetGuid(2)));

    private async Task<(string Status, int TimesRedeemed)> RedemptionAsync(Guid orderId) =>
        (await factory.QueryAsync(
            $"SELECT r.status, c.times_redeemed FROM pricing.promo_code_redemptions r JOIN pricing.promo_codes c ON c.id = r.promo_code_id WHERE r.order_id = '{orderId}'",
            r => (r.GetString(0), r.GetInt32(1)))).Single();

    [Fact]
    public async Task EventsWithoutAHandler_AreMarkedProcessed()
    {
        var admin = await factory.SuperAdminClientAsync();
        var variantId = await admin.NewVariantAsync();
        var buyer = await factory.NewBuyerAsync();
        var orderId = await buyer.CheckoutIdAsync(variantId);
        (await admin.AdminStatusAsync(orderId, "Confirmed")).StatusCode.ShouldBe(System.Net.HttpStatusCode.NoContent);

        await factory.DrainOutboxAsync();

        // No module handles OrderPlaced (P5); OrderStatusChanged is handled by Notifications since P4 Part B (B3).
        (await factory.QueryAsync(
                $"SELECT type, processed_at IS NOT NULL, attempts, last_error FROM platform.outbox_messages WHERE payload::text LIKE '%{orderId}%' ORDER BY occurred_at, id",
                r => (r.GetString(0)[(r.GetString(0).LastIndexOf('.') + 1)..], r.GetBoolean(1), r.GetInt32(2), r.IsDBNull(3) ? null : r.GetString(3))))
            .ShouldBe([("OrderPlaced", true, 0, (string?)null), ("OrderStatusChanged", true, 0, null)]);
    }

    [Fact]
    public async Task CancelAndReturn_RestoreStockAndReverseTheCode_Once()
    {
        var admin = await factory.SuperAdminClientAsync();
        var variantId = await admin.NewVariantAsync(stock: 20);
        var code = await admin.LivePromoCodeAsync(PricingTestHelpers.PromoCodeBody(value: 500, usageLimitPerCustomer: 5));
        var buyer = await factory.NewBuyerAsync();
        var cancelled = await buyer.CheckoutIdAsync(variantId, 3, code);
        var returned = await buyer.CheckoutIdAsync(variantId, 2, code);
        (await factory.StockAsync(variantId)).ShouldBe(15);

        (await buyer.Client.CustomerCancelAsync(cancelled)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await admin.AdvanceAsync(returned, "Confirmed", "Preparing", "OutForDelivery", "Delivered");
        (await admin.AdminReturnAsync(returned)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await factory.DrainOutboxAsync();

        (await factory.StockAsync(variantId)).ShouldBe(20);
        (await MovementsAsync(cancelled)).ShouldBe([("OrderPlaced", -3, null), ("OrderCancelled", 3, null)]);
        (await MovementsAsync(returned)).ShouldBe([("OrderPlaced", -2, null), ("OrderReturned", 2, null)]);
        (await RedemptionAsync(cancelled)).ShouldBe(("Reversed", 0));
        (await RedemptionAsync(returned)).Status.ShouldBe("Reversed");

        // Dispatching the same events again changes nothing more.
        await factory.ExecuteAsync(
            $"UPDATE platform.outbox_messages SET processed_at = NULL, attempts = 0 WHERE (type LIKE '%.OrderCancelled' OR type LIKE '%.OrderReturned') AND (payload::text LIKE '%{cancelled}%' OR payload::text LIKE '%{returned}%')");
        await factory.DrainOutboxAsync();
        (await factory.StockAsync(variantId)).ShouldBe(20);
        (await MovementsAsync(cancelled)).Count.ShouldBe(2);
        (await RedemptionAsync(cancelled)).ShouldBe(("Reversed", 0));
    }

    /// <summary>P5 A3b AC 7: each event alone gives the credit back, once, however often it is delivered.</summary>
    [Theory]
    [InlineData("cancel")]
    [InlineData("return")]
    public async Task CancelOrReturn_GivesTheCreditBack_Once(string action)
    {
        var admin = await factory.SuperAdminClientAsync();
        var variantId = await admin.NewVariantAsync();
        var buyer = await factory.NewBuyerAsync();
        await factory.GiveCreditAsync(buyer.CustomerId, 1_500, days: 90);
        var orderId = await buyer.CheckoutIdAsync(variantId);
        var withoutCredit = await buyer.CheckoutIdAsync(variantId);
        (await buyer.Client.QuoteAsync()).Long("creditAvailable").ShouldBe(0);

        foreach (var id in new[] { orderId, withoutCredit })
        {
            if (action == "cancel")
            {
                (await buyer.Client.CustomerCancelAsync(id)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
            }
            else
            {
                await admin.AdvanceAsync(id, "Confirmed", "Preparing", "OutForDelivery", "Delivered");
                (await admin.AdminReturnAsync(id)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
            }
        }

        await factory.DrainOutboxAsync();

        (string, long)[] expected = [("Earned", 1_500), ("Spent", -1_500), ("SpendReversed", 1_500)];
        (await factory.CreditRowsAsync(buyer.CustomerId)).ShouldBe(expected);
        (await buyer.Client.QuoteAsync()).Long("creditAvailable").ShouldBe(1_500);

        await factory.ExecuteAsync(
            $"UPDATE platform.outbox_messages SET processed_at = NULL, attempts = 0 WHERE (type LIKE '%.OrderCancelled' OR type LIKE '%.OrderReturned') AND payload::text LIKE '%{buyer.CustomerId}%'");
        await factory.DrainOutboxAsync();

        (await factory.CreditRowsAsync(buyer.CustomerId)).ShouldBe(expected);
        (await factory.QueryAsync(
                $"SELECT count(*) FROM platform.outbox_messages WHERE payload::text LIKE '%{buyer.CustomerId}%' AND (processed_at IS NULL OR last_error IS NOT NULL)",
                r => r.GetInt64(0)))
            .ShouldBe([0]);
        await factory.ShouldHoldCreditInvariantsAsync(buyer.CustomerId);
    }

    /// <summary>P5 A3b AC 7 with D-064: ordered two days ago with credit that expired yesterday.</summary>
    [Fact]
    public async Task CreditThatLapsedInTheMeantime_ComesBackForSevenDays_AndTheNextQuoteOffersIt()
    {
        Buyer buyer;
        Guid variantId, orderId;
        using (factory.Clock.Travel(TimeSpan.FromDays(-2)))
        {
            variantId = await (await factory.SuperAdminClientAsync()).NewVariantAsync();
            buyer = await factory.NewBuyerAsync();
            await factory.GiveCreditAsync(buyer.CustomerId, 1_500, days: 1);
            orderId = await buyer.CheckoutIdAsync(variantId);
        }

        var admin = await factory.SuperAdminClientAsync();
        (await admin.AdminCancelAsync(orderId)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await factory.DrainOutboxAsync();

        (await factory.QueryAsync(
                $"SELECT amount, remaining_amount, expires_at - available_at = interval '7 days' FROM rewards.reward_ledger WHERE customer_id = '{buyer.CustomerId}' AND entry_type = 'SpendReversed'",
                r => (r.GetInt64(0), r.GetInt64(1), r.GetBoolean(2))))
            .ShouldBe([(1_500, 1_500, true)]);
        var client = factory.Client((await factory.SignInCustomerAsync(buyer.Session.Phone)).AccessToken);
        await client.SetItemOkAsync(variantId, 2);
        var quote = await client.QuoteAsync();
        quote.Long("creditAvailable").ShouldBe(1_500);
        quote.Long("creditApplied").ShouldBe(1_500);
        var again = await client.PlaceOrderAsync(buyer.AddressId, quote.Long("total"));
        again.StatusCode.ShouldBe(HttpStatusCode.Created, await again.Content.ReadAsStringAsync(Ct));
        await factory.ShouldHoldCreditInvariantsAsync(buyer.CustomerId);
    }

    [Fact]
    public async Task Delivery_SetsFirstDeliveredOrderAtOnce()
    {
        var admin = await factory.SuperAdminClientAsync();
        var variantId = await admin.NewVariantAsync();
        var buyer = await factory.NewBuyerAsync();
        var first = await buyer.CheckoutIdAsync(variantId, 2);
        var second = await buyer.CheckoutIdAsync(variantId, 2);

        await admin.AdvanceAsync(first, "Confirmed", "Preparing", "OutForDelivery", "Delivered");
        await factory.DrainOutboxAsync();
        await using var db = factory.CreateDbContext();
        var firstAt = (await db.Customers.AsNoTracking().SingleAsync(c => c.Id == buyer.CustomerId, Ct)).FirstDeliveredOrderAt;
        firstAt.ShouldNotBeNull();

        await admin.AdvanceAsync(second, "Confirmed", "Preparing", "OutForDelivery", "Delivered");
        await factory.DrainOutboxAsync();
        (await db.Customers.AsNoTracking().SingleAsync(c => c.Id == buyer.CustomerId, Ct)).FirstDeliveredOrderAt.ShouldBe(firstAt);
    }

    [Fact]
    public async Task NewCustomerCodes_UseTheRealOrderHistory()
    {
        var admin = await factory.SuperAdminClientAsync();
        var variantId = await admin.NewVariantAsync();
        var code = await admin.LivePromoCodeAsync(PricingTestHelpers.PromoCodeBody(newCustomersOnly: true));
        var buyer = await factory.NewBuyerAsync();
        await buyer.Client.SetItemOkAsync(variantId, 2);
        (await buyer.Client.QuoteAsync(code)).GetProperty("promoCode").GetProperty("status").GetString().ShouldBe("Applied");

        var orderId = await buyer.CheckoutIdAsync(variantId, 2);
        await buyer.Client.SetItemOkAsync(variantId, 2);
        (await buyer.Client.QuoteAsync(code)).GetProperty("promoCode").GetProperty("status").GetString().ShouldBe("NotApplicable");

        (await buyer.Client.CustomerCancelAsync(orderId)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await buyer.Client.QuoteAsync(code)).GetProperty("promoCode").GetProperty("status").GetString().ShouldBe("Applied");

        using var scope = factory.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<ICustomerOrderHistory>().GetType().Name.ShouldBe("CustomerOrderHistory");
        typeof(ICustomerOrderHistory).Assembly.GetTypes().Concat(typeof(Zebda.Infrastructure.DependencyInjection).Assembly.GetTypes())
            .ShouldNotContain(t => t.Name == "NoOrderHistory");
    }

    [Fact]
    public async Task DeleteMe_IsBlockedByOpenOrdersOnly()
    {
        var admin = await factory.SuperAdminClientAsync();
        var variantId = await admin.NewVariantAsync();
        var buyer = await factory.NewBuyerAsync();
        var orderId = await buyer.CheckoutIdAsync(variantId, 2);

        foreach (var next in new[] { (string?)null, "Confirmed", "Preparing", "OutForDelivery" })
        {
            if (next is not null)
            {
                await admin.AdvanceAsync(orderId, next);
            }

            await (await buyer.Client.DeleteAsync("/api/v1/me", Ct)).ShouldBeProblemAsync(HttpStatusCode.Conflict, "profile.deletion_blocked");
        }

        await admin.AdvanceAsync(orderId, "Delivered");
        var cancelled = await buyer.CheckoutIdAsync(variantId, 2);
        (await admin.AdminCancelAsync(cancelled)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await buyer.Client.DeleteAsync("/api/v1/me", Ct)).StatusCode.ShouldBe(HttpStatusCode.Accepted);
    }

    [Fact]
    public async Task Anonymisation_RewritesTheOrderSnapshots_Idempotently()
    {
        var admin = await factory.SuperAdminClientAsync();
        var variantId = await admin.NewVariantAsync();
        var buyer = await factory.NewBuyerAsync();
        await buyer.Client.SetItemOkAsync(variantId, 2);
        var quote = await buyer.Client.QuoteAsync();
        var placed = await buyer.PlaceOrderAsync(quote.Long("total"), notes: "رن الجرس");
        placed.StatusCode.ShouldBe(HttpStatusCode.Created);
        var orderId = (await placed.JsonAsync()).GetProperty("orderId").GetGuid();
        await admin.AdvanceAsync(orderId, "Confirmed", "Preparing", "OutForDelivery", "Delivered");
        (await buyer.Client.DeleteAsync("/api/v1/me", Ct)).StatusCode.ShouldBe(HttpStatusCode.Accepted);

        using (factory.Clock.Travel(TimeSpan.FromDays(30).Add(TimeSpan.FromMinutes(1))))
        {
            await using (var scope = factory.Services.CreateAsyncScope())
            {
                await scope.ServiceProvider.GetRequiredService<AnonymiseCustomersJob>().RunAsync(Ct);
            }

            await factory.DrainOutboxAsync();
            await factory.ExecuteAsync($"UPDATE platform.outbox_messages SET processed_at = NULL, attempts = 0 WHERE type LIKE '%.CustomerAnonymized' AND payload->>'customerId' = '{buyer.CustomerId}'");
            await factory.DrainOutboxAsync();
        }

        (await factory.QueryAsync($"SELECT type FROM platform.outbox_messages WHERE payload->>'customerId' = '{buyer.CustomerId}' AND type LIKE '%Anonymized'", r => r.GetString(0)))
            .ShouldBe(["Zebda.Application.Identity.Contracts.CustomerAnonymized"]);
        await using var db = factory.CreateDbContext();
        var order = await db.Orders.AsNoTracking().Include(o => o.Items).Include(o => o.History).SingleAsync(o => o.Id == orderId, Ct);
        order.CustomerName.ShouldBe(Order.DeletedCustomerName);
        order.CustomerPhone.ShouldBe("deleted:" + buyer.CustomerId.ToString().ToLowerInvariant());
        order.Notes.ShouldBeNull();
        order.DeliveryAddress.ShouldBe(new DeliveryAddressSnapshot(null, "القاهرة", "مدينة نصر", null, null, null, null, null, null, null));
        order.Total.ShouldBe(quote.Long("total"));
        order.Items.Single().Quantity.ShouldBe(2);
        order.History.Count.ShouldBe(5);
        (await factory.QueryAsync($"SELECT delivery_address::text FROM ordering.orders WHERE id = '{orderId}'", r => r.GetString(0)))
            .Single().ShouldNotContain("street");

        var details = await admin.AdminOrderAsync(orderId);
        details.GetProperty("customer").GetProperty("name").GetString().ShouldBe(Order.DeletedCustomerName);
        details.GetProperty("deliveryAddress").GetProperty("label").GetString().ShouldBe(string.Empty);
    }
}
