using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Application.Abstractions;
using Zebda.Application.Ordering.Contracts;

namespace Zebda.Api.IntegrationTests.Ordering;

// Runs after the parallel collections: Hangfire keeps one process-wide JobStorage.Current, so two hosts starting at the
// same time could capture each other's storage (and this container is gone once the class finishes).
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class CheckoutConcurrencyCollection : ICollectionFixture<ZebdaApiFactory>
{
    public const string Name = "checkout-concurrency";
}

/// <summary>
/// P4.8 / AC 17: real parallel requests (separate clients) against their own PostgreSQL container, so no other test
/// class touches this database while the races run.
/// </summary>
[Collection(CheckoutConcurrencyCollection.Name)]
public class CheckoutConcurrencyTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<(HttpStatusCode Status, JsonElement Body)> ReadAsync(HttpResponseMessage response) =>
        (response.StatusCode, await response.JsonAsync());

    private static string? Code(JsonElement body) => body.TryGetProperty("code", out var code) ? code.GetString() : null;

    private async Task<long> CountAsync(string sql) => (await factory.QueryAsync(sql, r => r.GetInt64(0))).Single();

    [Fact]
    public async Task A_LastUnit_ExactlyOneOfTenCustomersGetsIt()
    {
        var admin = await factory.SuperAdminClientAsync();
        var variantId = await admin.NewVariantAsync(stock: 1, price: 20_000);
        var buyers = new List<(Buyer Buyer, long Total)>();
        for (var i = 0; i < 10; i++)
        {
            var buyer = await factory.NewBuyerAsync();
            await buyer.Client.SetItemOkAsync(variantId, 1);
            buyers.Add((buyer, (await buyer.Client.QuoteAsync()).Long("total")));
        }

        var results = await Task.WhenAll(buyers.Select(async b => await ReadAsync(await b.Buyer.PlaceOrderAsync(b.Total))));

        results.Count(r => r.Status == HttpStatusCode.Created).ShouldBe(1);
        foreach (var (status, body) in results.Where(r => r.Status != HttpStatusCode.Created))
        {
            status.ShouldBe(HttpStatusCode.Conflict);
            Code(body).ShouldBeOneOf("checkout.insufficient_stock", "checkout.cart_has_issues");
            body.TryGetProperty("quote", out _).ShouldBeTrue();
        }

        (await factory.StockAsync(variantId)).ShouldBe(0);
        (await CountAsync($"SELECT count(*) FROM catalog.stock_movements WHERE variant_id = '{variantId}' AND reason = 'OrderPlaced'")).ShouldBe(1);
        (await CountAsync($"SELECT count(*) FROM ordering.order_items WHERE variant_id = '{variantId}'")).ShouldBe(1);
        (await CountAsync("SELECT count(*) FROM catalog.product_variants WHERE stock_qty < 0")).ShouldBe(0);
    }

    [Fact]
    public async Task B_SameKeyInParallel_CreatesOneOrder()
    {
        var admin = await factory.SuperAdminClientAsync();
        var variantId = await admin.NewVariantAsync();
        var buyer = await factory.NewBuyerAsync();
        await buyer.Client.SetItemOkAsync(variantId, 2);
        var total = (await buyer.Client.QuoteAsync()).Long("total");
        var key = Guid.NewGuid();
        var clients = Enumerable.Range(0, 5).Select(_ => factory.Client(buyer.Session.AccessToken)).ToList();

        var results = await Task.WhenAll(clients.Select(async c => await ReadAsync(await c.PlaceOrderAsync(buyer.AddressId, total, key: key))));

        var created = results.Where(r => r.Status == HttpStatusCode.Created).ToList();
        created.ShouldNotBeEmpty();
        var orderId = created[0].Body.GetProperty("orderId").GetGuid();
        created.ShouldAllBe(r => r.Body.GetProperty("orderId").GetGuid() == orderId);
        results.Where(r => r.Status != HttpStatusCode.Created)
            .ShouldAllBe(r => r.Status == HttpStatusCode.Conflict && Code(r.Body) == "common.idempotency_in_progress");
        (await CountAsync($"SELECT count(*) FROM ordering.orders WHERE customer_id = '{buyer.CustomerId}'")).ShouldBe(1);

        var replay = await ReadAsync(await buyer.PlaceOrderAsync(total, key: key));
        replay.Status.ShouldBe(HttpStatusCode.Created);
        replay.Body.GetProperty("orderId").GetGuid().ShouldBe(orderId);
    }

    [Fact]
    public async Task C_SameCustomerDifferentKeys_AreSerialisedByTheCustomerLock()
    {
        var admin = await factory.SuperAdminClientAsync();
        var variantId = await admin.NewVariantAsync();
        var buyer = await factory.NewBuyerAsync();
        await buyer.Client.SetItemOkAsync(variantId, 2);
        var total = (await buyer.Client.QuoteAsync()).Long("total");
        var clients = Enumerable.Range(0, 5).Select(_ => factory.Client(buyer.Session.AccessToken)).ToList();

        var results = await Task.WhenAll(clients.Select(async c => await ReadAsync(await c.PlaceOrderAsync(buyer.AddressId, total))));

        results.Count(r => r.Status == HttpStatusCode.Created).ShouldBe(1);
        results.Where(r => r.Status != HttpStatusCode.Created).ShouldAllBe(r => r.Status == HttpStatusCode.Conflict && Code(r.Body) == "checkout.cart_empty");
        (await CountAsync($"SELECT count(*) FROM ordering.orders WHERE customer_id = '{buyer.CustomerId}'")).ShouldBe(1);
    }

    [Fact]
    public async Task D_PromoTotalLimit_IsNeverExceeded()
    {
        var admin = await factory.SuperAdminClientAsync();
        var variantId = await admin.NewVariantAsync();
        var created = await admin.CreatePromoCodeAsync(PricingTestHelpers.PromoCodeBody(usageLimitTotal: 1));
        var codeId = created.GetProperty("id").GetGuid();
        var code = created.GetProperty("code").GetString()!;
        await admin.LifecycleAsync("promo-codes", codeId, "activate");
        var buyers = new List<(Buyer Buyer, long Total)>();
        for (var i = 0; i < 5; i++)
        {
            var buyer = await factory.NewBuyerAsync();
            await buyer.Client.SetItemOkAsync(variantId, 2);
            buyers.Add((buyer, (await buyer.Client.QuoteAsync(code)).Long("total")));
        }

        var results = await Task.WhenAll(buyers.Select(async b => await ReadAsync(await b.Buyer.PlaceOrderAsync(b.Total, code))));

        results.Count(r => r.Status == HttpStatusCode.Created).ShouldBe(1);
        foreach (var (status, body) in results.Where(r => r.Status != HttpStatusCode.Created))
        {
            status.ShouldBe(HttpStatusCode.UnprocessableEntity);
            Code(body).ShouldBe("pricing.promo_limit_reached");
            body.TryGetProperty("quote", out _).ShouldBeTrue();
        }

        (await CountAsync($"SELECT times_redeemed FROM pricing.promo_codes WHERE id = '{codeId}'")).ShouldBe(1);
        (await CountAsync($"SELECT count(*) FROM pricing.promo_code_redemptions WHERE promo_code_id = '{codeId}' AND status = 'Applied'")).ShouldBe(1);
        (await CountAsync($"SELECT count(*) FROM ordering.orders WHERE promo_code = '{code}'")).ShouldBe(1);
        (await CountAsync($"SELECT count(*) FROM ordering.order_items WHERE variant_id = '{variantId}'")).ShouldBe(1);
    }

    [Fact]
    public async Task E_DeleteVersusCheckout_NeverLeavesAnOrderForADeletedCustomer()
    {
        var admin = await factory.SuperAdminClientAsync();
        var variantId = await admin.NewVariantAsync(stock: 100);
        var outcomes = new List<string>();

        for (var round = 0; round < 20; round++)
        {
            var buyer = await factory.NewBuyerAsync();
            await buyer.Client.SetItemOkAsync(variantId, 2);
            var total = (await buyer.Client.QuoteAsync()).Long("total");
            var deleteClient = factory.Client(buyer.Session.AccessToken);

            var checkout = buyer.PlaceOrderAsync(total);
            var delete = deleteClient.DeleteAsync("/api/v1/me", Ct);
            await Task.WhenAll(checkout, delete);
            var checkoutStatus = (await checkout).StatusCode;
            var deleteStatus = (await delete).StatusCode;
            var orders = await CountAsync($"SELECT count(*) FROM ordering.orders WHERE customer_id = '{buyer.CustomerId}'");

            if (checkoutStatus == HttpStatusCode.Created)
            {
                deleteStatus.ShouldBe(HttpStatusCode.Conflict, $"round {round}");
                orders.ShouldBe(1);
                outcomes.Add("order");
            }
            else
            {
                checkoutStatus.ShouldBe(HttpStatusCode.Unauthorized, $"round {round}");
                deleteStatus.ShouldBe(HttpStatusCode.Accepted, $"round {round}");
                orders.ShouldBe(0);
                outcomes.Add("deleted");
            }
        }

        (await CountAsync(
                "SELECT count(*) FROM ordering.orders o JOIN identity.customers c ON c.id = o.customer_id WHERE c.status = 'PendingDeletion'"))
            .ShouldBe(0);
        TestContext.Current.SendDiagnosticMessage($"delete vs checkout: {outcomes.Count(o => o == "order")} orders, {outcomes.Count(o => o == "deleted")} deletions");
    }

    [Fact]
    public async Task F_CustomerCancelVersusAdminPreparing_ExactlyOneWins()
    {
        var admin = await factory.SuperAdminClientAsync();
        var variantId = await admin.NewVariantAsync(stock: 100);

        for (var round = 0; round < 5; round++)
        {
            var buyer = await factory.NewBuyerAsync();
            var orderId = await buyer.CheckoutIdAsync(variantId, 2);
            await admin.AdvanceAsync(orderId, "Confirmed");
            var stockBefore = await factory.StockAsync(variantId);
            var adminClient = await factory.SuperAdminClientAsync();

            var cancel = buyer.Client.CustomerCancelAsync(orderId);
            var advance = adminClient.AdminStatusAsync(orderId, "Preparing");
            await Task.WhenAll(cancel, advance);

            var statuses = new[] { (await cancel).StatusCode, (await advance).StatusCode };
            statuses.Count(s => s == HttpStatusCode.NoContent).ShouldBe(1, $"round {round}");
            var final = (await factory.QueryAsync($"SELECT status FROM ordering.orders WHERE id = '{orderId}'", r => r.GetString(0))).Single();
            (await CountAsync($"SELECT count(*) FROM ordering.order_status_history WHERE order_id = '{orderId}'")).ShouldBe(3);
            if (final == "Cancelled")
            {
                await (await advance).ShouldBeProblemAsync(HttpStatusCode.Conflict, "order.invalid_transition");
            }
            else
            {
                final.ShouldBe("Preparing");
                await (await cancel).ShouldBeProblemAsync(HttpStatusCode.Conflict, "order.cannot_cancel");
            }

            await factory.DrainOutboxAsync();
            (await factory.StockAsync(variantId)).ShouldBe(final == "Cancelled" ? stockBefore + 2 : stockBefore);
        }
    }

    [Fact]
    public async Task G_TheSameCancellationDispatchedTwiceAtOnce_RestoresStockOnce()
    {
        var admin = await factory.SuperAdminClientAsync();
        var variantId = await admin.NewVariantAsync(stock: 10);
        var buyer = await factory.NewBuyerAsync();
        var orderId = await buyer.CheckoutIdAsync(variantId, 3);
        await factory.DrainOutboxAsync();
        (await buyer.Client.CustomerCancelAsync(orderId)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var cancelled = new OrderCancelled(orderId, buyer.CustomerId, [new OrderStockLine(variantId, 3)], OrderActorKind.Customer, DateTimeOffset.UtcNow);

        async Task DispatchAsync()
        {
            await using var scope = factory.Services.CreateAsyncScope();
            foreach (var handler in scope.ServiceProvider.GetServices<IDomainEventHandler<OrderCancelled>>())
            {
                await handler.HandleAsync(cancelled, Ct);
            }
        }

        await Task.WhenAll(DispatchAsync(), DispatchAsync());
        await factory.DrainOutboxAsync();

        (await factory.StockAsync(variantId)).ShouldBe(10);
        (await CountAsync($"SELECT count(*) FROM catalog.stock_movements WHERE reference_id = '{orderId}' AND reason = 'OrderCancelled'")).ShouldBe(1);
    }

    /// <summary>P5 A3b AC 5: more credit than one order needs, so a second spend would be possible if nothing stopped it.</summary>
    [Fact]
    public async Task H_CreditOfOneCustomer_IsSpentByOneOfFiveParallelCheckouts()
    {
        var admin = await factory.SuperAdminClientAsync();
        var variantId = await admin.NewVariantAsync();
        var buyer = await factory.NewBuyerAsync();
        await factory.GiveCreditAsync(buyer.CustomerId, 30_000);
        await buyer.Client.SetItemOkAsync(variantId, 2);
        var quote = await buyer.Client.QuoteAsync();
        quote.Long("creditApplied").ShouldBe(20_000);
        var clients = Enumerable.Range(0, 5).Select(_ => factory.Client(buyer.Session.AccessToken)).ToList();

        var results = await Task.WhenAll(clients.Select(async c => await ReadAsync(await c.PlaceOrderAsync(buyer.AddressId, quote.Long("total")))));

        results.Count(r => r.Status == HttpStatusCode.Created).ShouldBe(1);
        results.Where(r => r.Status != HttpStatusCode.Created).ShouldAllBe(r => r.Status == HttpStatusCode.Conflict && Code(r.Body) == "checkout.cart_empty");
        (await factory.CreditRowsAsync(buyer.CustomerId)).ShouldBe([("Earned", 30_000), ("Spent", -20_000)]);
        await factory.ShouldHoldCreditInvariantsAsync(buyer.CustomerId);
    }

    /// <summary>
    /// P5 A3b AC 5: whoever locks the balance first wins. The order either has the credit, and the reversal makes debt, or it
    /// does not exist.
    /// </summary>
    [Fact]
    public async Task I_CheckoutVersusReversal_NeverUsesTheCreditTwice()
    {
        var admin = await factory.SuperAdminClientAsync();
        var variantId = await admin.NewVariantAsync(stock: 100);
        var outcomes = new List<string>();

        for (var round = 0; round < 15; round++)
        {
            var buyer = await factory.NewBuyerAsync();
            var reward = await factory.GiveCreditAsync(buyer.CustomerId, 1_000);
            await buyer.Client.SetItemOkAsync(variantId, 2);
            var total = (await buyer.Client.QuoteAsync()).Long("total");
            var stock = await factory.StockAsync(variantId);

            var checkout = buyer.PlaceOrderAsync(total);
            // Different delays move the reversal through the checkout transaction.
            var reversal = Task.Run(
                async () =>
                {
                    await Task.Delay(round * 2, Ct);
                    await factory.ReverseCreditAsync(reward);
                },
                Ct);
            await Task.WhenAll(checkout, reversal);

            var (status, body) = await ReadAsync(await checkout);
            var rows = await factory.CreditRowsAsync(buyer.CustomerId);
            var applied = await factory.QueryAsync($"SELECT credit_applied FROM ordering.orders WHERE customer_id = '{buyer.CustomerId}'", r => r.GetInt64(0));
            if (status == HttpStatusCode.Created)
            {
                applied.ShouldBe([1_000]);
                rows.ShouldBe([("Earned", 1_000), ("Spent", -1_000), ("Reversed", -1_000)], ignoreOrder: true);
                outcomes.Add("order");
            }
            else
            {
                (status, Code(body)).ShouldBe((HttpStatusCode.Conflict, "checkout.price_changed"), $"round {round}");
                body.GetProperty("quote").Long("creditAvailable").ShouldBe(0);
                applied.ShouldBeEmpty();
                rows.ShouldBe([("Earned", 1_000), ("Reversed", -1_000)]);
                (await factory.StockAsync(variantId)).ShouldBe(stock);
                outcomes.Add("reversal");
            }

            await factory.ShouldHoldCreditInvariantsAsync(buyer.CustomerId);
        }

        TestContext.Current.SendDiagnosticMessage($"checkout vs reversal: {outcomes.Count(o => o == "order")} orders, {outcomes.Count(o => o == "reversal")} refused");
    }
}
