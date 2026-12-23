using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Application.Catalog.Contracts;
using Zebda.Application.Ordering.Abstractions;
using Zebda.Domain.Ordering;

namespace Zebda.Api.IntegrationTests.Ordering;

/// <summary>P5 A3b AC 1–4, 6 and 10: reward credit in the quote and in <c>POST /orders</c>.</summary>
public partial class PlaceOrderTests
{
    [Fact]
    public async Task Credit_PaysPartOfTheOrder_AndIsRecordedOnce()
    {
        var admin = await factory.SuperAdminClientAsync();
        var variantId = await admin.NewVariantAsync(price: 3_380);
        var buyer = await factory.NewBuyerAsync();
        await factory.GiveCreditAsync(buyer.CustomerId, 1_500);
        await buyer.Client.SetItemOkAsync(variantId, 2);
        try
        {
            (await admin.SendJsonAsync(HttpMethod.Put, "/api/v1/admin/settings/delivery", new { flatFee = 2_500, freeThreshold = 50_000, minOrder = 5_000 }, "\"0\""))
                .StatusCode.ShouldBe(HttpStatusCode.OK);
            var without = await buyer.Client.QuoteAsync(useCredit: false);
            var quote = await buyer.Client.QuoteAsync();
            without.Long("total").ShouldBe(6_760 + 2_500);
            (quote.Long("creditAvailable"), quote.Long("creditApplied"), quote.Long("total")).ShouldBe((1_500, 1_500, 7_760));
            quote.Long("discountTotal").ShouldBe(0);
            quote.GetProperty("discounts").GetArrayLength().ShouldBe(0);

            var response = await buyer.PlaceOrderAsync(quote.Long("total"));

            response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync(Ct));
            var orderId = (await response.JsonAsync()).GetProperty("orderId").GetGuid();
            (await factory.QueryAsync(
                    $"SELECT source_type, source_id, amount FROM rewards.reward_ledger WHERE customer_id = '{buyer.CustomerId}' AND entry_type = 'Spent'",
                    r => (r.GetString(0), r.GetGuid(1), r.GetInt64(2))))
                .ShouldBe([("Order", orderId, -1_500)]);
            (await factory.QueryAsync($"SELECT source, amount FROM ordering.order_discounts WHERE order_id = '{orderId}'", r => (r.GetString(0), r.GetInt64(1))))
                .ShouldBe([("RewardCredit", 1_500)]);
            foreach (var details in new[] { await buyer.Client.CustomerOrderAsync(orderId), await admin.AdminOrderAsync(orderId) })
            {
                (details.Long("creditApplied"), details.Long("total")).ShouldBe((1_500, 7_760));
            }

            (await buyer.Client.QuoteAsync()).Long("creditAvailable").ShouldBe(0);
            await factory.ShouldHoldCreditInvariantsAsync(buyer.CustomerId);
        }
        finally
        {
            await factory.ResetSettingsAsync();
        }
    }

    /// <summary>The fee depends on the subtotal alone (08 §7): charged below the threshold, free above it, credit or not.</summary>
    [Theory]
    [InlineData(20_000, 2_500)]
    [InlineData(50_000, 0)]
    public async Task CreditAboveThePayableAmount_PaysOnlyThat_AndTheRestStays(long subtotal, long deliveryFee)
    {
        var admin = await factory.SuperAdminClientAsync();
        var variantId = await admin.NewVariantAsync(price: subtotal);
        var buyer = await factory.NewBuyerAsync();
        await factory.GiveCreditAsync(buyer.CustomerId, 60_000);
        await buyer.Client.SetItemOkAsync(variantId, 1);
        var quote = await buyer.Client.QuoteAsync();
        (quote.Long("creditAvailable"), quote.Long("creditApplied")).ShouldBe((60_000, subtotal));
        (quote.Long("deliveryFee"), quote.Long("total")).ShouldBe((deliveryFee, deliveryFee));
        quote.GetProperty("canCheckout").GetBoolean().ShouldBeTrue();

        (await buyer.PlaceOrderAsync(deliveryFee)).StatusCode.ShouldBe(HttpStatusCode.Created);

        (await factory.CreditRowsAsync(buyer.CustomerId)).ShouldBe([("Earned", 60_000), ("Spent", -subtotal)]);
        (await buyer.Client.QuoteAsync()).Long("creditAvailable").ShouldBe(60_000 - subtotal);
        await factory.ShouldHoldCreditInvariantsAsync(buyer.CustomerId);
    }

    [Fact]
    public async Task UseCreditFalse_SpendsNothing_AndExpiredCreditIsNeverOffered()
    {
        var admin = await factory.SuperAdminClientAsync();
        var variantId = await admin.NewVariantAsync();
        var buyer = await factory.NewBuyerAsync();
        using (factory.Clock.Travel(TimeSpan.FromDays(-2)))
        {
            // Both before the expiry: a later ledger write would already record it.
            await factory.GiveCreditAsync(buyer.CustomerId, 700, days: 1);
            await factory.GiveCreditAsync(buyer.CustomerId, 1_000);
        }

        (await buyer.Client.GetCartAsync()).Long("creditAvailable").ShouldBe(1_000);
        await buyer.Client.SetItemOkAsync(variantId, 2);
        (await buyer.Client.QuoteAsync()).Long("creditApplied").ShouldBe(1_000);
        var quote = await buyer.Client.QuoteAsync(useCredit: false);
        (quote.Long("creditAvailable"), quote.Long("creditApplied"), quote.Long("total")).ShouldBe((1_000, 0, 22_500));

        (await buyer.PlaceOrderAsync(22_500, useCredit: false)).StatusCode.ShouldBe(HttpStatusCode.Created);

        (await factory.CreditRowsAsync(buyer.CustomerId)).ShouldBe([("Earned", 700), ("Earned", 1_000)]);
        await factory.ShouldHoldCreditInvariantsAsync(buyer.CustomerId);

        // The expired lot is still open in the table, but the next order cannot use it.
        await buyer.Client.SetItemOkAsync(variantId, 2);
        (await buyer.PlaceOrderAsync(22_500 - 1_000)).StatusCode.ShouldBe(HttpStatusCode.Created);
        (await factory.CreditRowsAsync(buyer.CustomerId)).ShouldBe([("Earned", 700), ("Earned", 1_000), ("Expired", -700), ("Spent", -1_000)], ignoreOrder: true);
        await factory.ShouldHoldCreditInvariantsAsync(buyer.CustomerId);
    }

    /// <summary>The refusal must price the cart with the request's own <c>useCredit</c>.</summary>
    [Fact]
    public async Task UseCreditFalse_RefusedForTheTotal_AnswersWithAQuoteWithoutCredit()
    {
        var admin = await factory.SuperAdminClientAsync();
        var variantId = await admin.NewVariantAsync();
        var buyer = await factory.NewBuyerAsync();
        await factory.GiveCreditAsync(buyer.CustomerId, 1_000);
        await buyer.Client.SetItemOkAsync(variantId, 2);

        var problem = await (await buyer.PlaceOrderAsync(21_500, useCredit: false)).ShouldBeProblemAsync(HttpStatusCode.Conflict, "checkout.price_changed");

        var quote = problem.GetProperty("quote");
        (quote.Long("creditAvailable"), quote.Long("creditApplied"), quote.Long("total")).ShouldBe((1_000, 0, 22_500));
        (await factory.CreditRowsAsync(buyer.CustomerId)).ShouldBe([("Earned", 1_000)]);
        (await buyer.PlaceOrderAsync(22_500, useCredit: false)).StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    /// <summary>
    /// Worked out by hand from 08 §7: 30,333 of goods, 2,700 promotion, a code of 2,763 trimmed to 1,849 by the cap of 15 %, 25,784 payable,
    /// 25,000 credit, 2,500 delivery.
    /// </summary>
    [Fact]
    public async Task PromotionCodeCapAndCredit_TogetherGiveOneTotal()
    {
        var admin = await factory.SuperAdminClientAsync();
        var promoted = await admin.CreateCategoryIdAsync();
        var (_, sale) = await admin.PublishProductAsync(promoted, price: 10_000, salePrice: 9_000, stock: 50);
        var other = await admin.NewVariantAsync(price: 3_333);
        var promotion = await admin.LivePromotionAsync(PricingTestHelpers.PromotionBody(scope: "Category", targetIds: [promoted]));
        var code = await admin.LivePromoCodeAsync(PricingTestHelpers.PromoCodeBody());
        var buyer = await factory.NewBuyerAsync();
        await factory.GiveCreditAsync(buyer.CustomerId, 25_000);
        await buyer.Client.SetItemOkAsync(sale, 3);
        await buyer.Client.SetItemOkAsync(other, 1);
        try
        {
            (await admin.SendJsonAsync(HttpMethod.Put, "/api/v1/admin/settings/discount-cap", new { maxPercentBp = 1_500 }, "\"0\"")).StatusCode.ShouldBe(HttpStatusCode.OK);

            var quote = await buyer.Client.QuoteAsync(code);

            (quote.Long("subtotal"), quote.Long("discountTotal"), quote.Long("creditApplied"), quote.Long("deliveryFee"), quote.Long("total"))
                .ShouldBe((30_333, 4_549, 25_000, 2_500, 3_284));
            quote.GetProperty("discounts").EnumerateArray().Select(d => (d.GetProperty("source").GetString(), d.Long("amount")))
                .ShouldBe([("Promotion", 2_700), ("PromoCode", 1_849)]);
            var response = await buyer.PlaceOrderAsync(3_284, code);
            response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync(Ct));
            var order = await buyer.Client.CustomerOrderAsync((await response.JsonAsync()).GetProperty("orderId").GetGuid());
            (order.Long("subtotal"), order.Long("discountTotal"), order.Long("creditApplied"), order.Long("deliveryFee"), order.Long("total"))
                .ShouldBe((30_333, 4_549, 25_000, 2_500, 3_284));
            await factory.ShouldHoldCreditInvariantsAsync(buyer.CustomerId);
        }
        finally
        {
            await admin.LifecycleAsync("promotions", promotion, "end");
            await factory.ResetSettingsAsync();
        }
    }

    [Fact]
    public async Task CreditReversedBeforeTheRequest_IsPriceChanged_WithTheNewQuote()
    {
        var admin = await factory.SuperAdminClientAsync();
        var variantId = await admin.NewVariantAsync();
        var buyer = await factory.NewBuyerAsync();
        var reward = await factory.GiveCreditAsync(buyer.CustomerId, 1_000);
        await buyer.Client.SetItemOkAsync(variantId, 2);
        var total = (await buyer.Client.QuoteAsync()).Long("total");
        await factory.ReverseCreditAsync(reward);

        var problem = await (await buyer.PlaceOrderAsync(total)).ShouldBeProblemAsync(HttpStatusCode.Conflict, "checkout.price_changed");

        var quote = problem.GetProperty("quote");
        (quote.Long("creditAvailable"), quote.Long("creditApplied"), quote.Long("total")).ShouldBe((0, 0, total + 1_000));
        (await CountsAsync(buyer.CustomerId, variantId)).ShouldBe((0, 0, 0, 0));
        (await buyer.PlaceOrderAsync(total + 1_000)).StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    /// <summary>The credit disappears after the cart was priced and the stock taken, just before the spend.</summary>
    [Theory]
    [InlineData("reversed")]
    [InlineData("expired")]
    public async Task CreditGoneBetweenPricingAndSpending_IsPriceChanged_AndNothingIsWritten(string how)
    {
        var admin = await factory.SuperAdminClientAsync();
        var variantId = await admin.NewVariantAsync(stock: 10);
        var code = await admin.LivePromoCodeAsync(PricingTestHelpers.PromoCodeBody(value: 1000));
        var buyer = await factory.NewBuyerAsync();
        var reward = await factory.GiveCreditAsync(buyer.CustomerId, 1_000, days: 1);
        await factory.GiveCreditAsync(buyer.CustomerId, 300, days: 90);
        await buyer.Client.SetItemOkAsync(variantId, 2);
        var total = (await buyer.Client.QuoteAsync(code)).Long("total");
        total.ShouldBe(20_000 - 2_000 - 1_300 + 2_500);
        await using var host = HostWith(services => services.AddScoped<IOrderStock>(sp => new StockThen(Original<IOrderStock>(sp), async () =>
        {
            if (how == "reversed")
            {
                await factory.ReverseCreditAsync(reward);
            }
            else
            {
                factory.Clock.Advance(TimeSpan.FromDays(2));
            }
        })));
        JsonElement problem;
        try
        {
            problem = await (await ClientOf(host, buyer).PlaceOrderAsync(buyer.AddressId, total, code)).ShouldBeProblemAsync(HttpStatusCode.Conflict, "checkout.price_changed");
        }
        finally
        {
            factory.Clock.Reset();
        }

        var quote = problem.GetProperty("quote");
        (quote.Long("creditAvailable"), quote.Long("creditApplied"), quote.Long("total")).ShouldBe((300, 300, total + 1_000));
        (await CountsAsync(buyer.CustomerId, variantId)).ShouldBe((0, 0, 0, 0));
        (await factory.StockAsync(variantId)).ShouldBe(10);
        (await factory.QueryAsync($"SELECT times_redeemed FROM pricing.promo_codes WHERE code = '{code}'", r => r.GetInt32(0))).ShouldBe([0]);
        (await buyer.Client.GetCartAsync()).GetProperty("lines")[0].GetProperty("quantity").GetInt32().ShouldBe(2);
        (await factory.CreditRowsAsync(buyer.CustomerId)).ShouldNotContain(r => r.Type == "Spent" || r.Type == "Expired");
        await factory.ShouldHoldCreditInvariantsAsync(buyer.CustomerId);
    }

    /// <summary>The unique key is the last guard (D-047): it fails on the save after the spend, which must still answer 409, not 500.</summary>
    [Fact]
    public async Task DuplicateOrderKey_AfterTheSpend_Is409_AndGivesTheCreditBack()
    {
        var admin = await factory.SuperAdminClientAsync();
        var variantId = await admin.NewVariantAsync(stock: 10);
        var buyer = await factory.NewBuyerAsync();
        var key = Guid.NewGuid();
        var orderId = await buyer.CheckoutIdAsync(variantId, 2);
        await factory.ExecuteAsync($"UPDATE ordering.orders SET idempotency_key = '{key}' WHERE id = '{orderId}'");
        await factory.GiveCreditAsync(buyer.CustomerId, 1_000);
        await buyer.Client.SetItemOkAsync(variantId, 2);
        var total = (await buyer.Client.QuoteAsync()).Long("total");
        await using var host = HostWith(services => services.AddScoped<IOrderRepository>(sp => new BlindOrders(Original<IOrderRepository>(sp))));

        var response = await ClientOf(host, buyer).PlaceOrderAsync(buyer.AddressId, total, key: key);

        await response.ShouldBeProblemAsync(HttpStatusCode.Conflict, "common.idempotency_in_progress");
        await ShouldBeUntouchedAsync(buyer, variantId, orders: 1, stock: 8);
    }

    [Fact]
    public async Task AnyOtherFailureAfterTheSpend_RollsItBack()
    {
        var admin = await factory.SuperAdminClientAsync();
        var variantId = await admin.NewVariantAsync(stock: 10);
        var buyer = await factory.NewBuyerAsync();
        await factory.GiveCreditAsync(buyer.CustomerId, 1_000);
        await buyer.Client.SetItemOkAsync(variantId, 2);
        var total = (await buyer.Client.QuoteAsync()).Long("total");
        var numbers = new BrokenNumbers();
        await using var host = HostWith(services => services.AddSingleton<IOrderNumberGenerator>(numbers));

        var response = await ClientOf(host, buyer).PlaceOrderAsync(buyer.AddressId, total);

        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        numbers.Calls.ShouldBe(1);
        await ShouldBeUntouchedAsync(buyer, variantId, orders: 0, stock: 10);
        (await buyer.PlaceOrderAsync(total)).StatusCode.ShouldBe(HttpStatusCode.Created);
        await factory.ShouldHoldCreditInvariantsAsync(buyer.CustomerId);
    }

    private async Task ShouldBeUntouchedAsync(Buyer buyer, Guid variantId, int orders, int stock)
    {
        (await CountsAsync(buyer.CustomerId, variantId)).Orders.ShouldBe(orders);
        (await factory.StockAsync(variantId)).ShouldBe(stock);
        (await factory.CreditRowsAsync(buyer.CustomerId)).ShouldBe([("Earned", 1_000)]);
        var cart = await buyer.Client.GetCartAsync();
        cart.GetProperty("lines").GetArrayLength().ShouldBe(1);
        cart.Long("creditAvailable").ShouldBe(1_000);
        await factory.ShouldHoldCreditInvariantsAsync(buyer.CustomerId);
    }

    private WebApplicationFactory<Program> HostWith(Action<IServiceCollection> replace) =>
        factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            // Keep the real implementations reachable for the wrappers.
            foreach (var type in new[] { typeof(IOrderStock), typeof(IOrderRepository), typeof(IOrderNumberGenerator) })
            {
                services.TryAddScoped(services.Last(d => d.ServiceType == type).ImplementationType!);
            }

            _originals = services.Where(d => d.ImplementationType is not null).GroupBy(d => d.ServiceType).ToDictionary(g => g.Key, g => g.Last().ImplementationType!);
            replace(services);
        }));

    private Dictionary<Type, Type> _originals = [];

    private T Original<T>(IServiceProvider services) => (T)services.GetRequiredService(_originals[typeof(T)]);

    private static HttpClient ClientOf(WebApplicationFactory<Program> host, Buyer buyer)
    {
        var client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", buyer.Session.AccessToken);
        return client;
    }

    /// <summary>Takes the stock, then runs <paramref name="then"/> outside the checkout's transaction.</summary>
    private sealed class StockThen(IOrderStock inner, Func<Task> then) : IOrderStock
    {
        public async Task<bool> TryDecrementAsync(Guid orderId, IReadOnlyList<OrderStockLine> lines, CancellationToken cancellationToken)
        {
            var taken = await inner.TryDecrementAsync(orderId, lines, cancellationToken);
            await then();
            return taken;
        }
    }

    /// <summary>Does not see the order that already has the key, as when both requests check at the same time.</summary>
    private sealed class BlindOrders(IOrderRepository inner) : IOrderRepository
    {
        public void Add(Order order) => inner.Add(order);

        public Task<Order?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken) => inner.GetForUpdateAsync(id, cancellationToken);

        public Task<bool> HasOpenOrderAsync(Guid customerId, CancellationToken cancellationToken) => inner.HasOpenOrderAsync(customerId, cancellationToken);

        public Task<bool> ExistsForKeyAsync(Guid customerId, string idempotencyKey, CancellationToken cancellationToken) => Task.FromResult(false);

        public Task<int> AnonymizeCustomerAsync(Guid customerId, string customerName, string tombstonePhone, CancellationToken cancellationToken) =>
            inner.AnonymizeCustomerAsync(customerId, customerName, tombstonePhone, cancellationToken);
    }

    private sealed class BrokenNumbers : IOrderNumberGenerator
    {
        public int Calls { get; private set; }

        public Task<string> NextAsync(CancellationToken cancellationToken)
        {
            Calls++;
            throw new InvalidOperationException("No number.");
        }
    }
}
