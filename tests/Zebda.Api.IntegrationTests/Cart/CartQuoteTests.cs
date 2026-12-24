using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Application.Ordering.Contracts;
using Zebda.Domain.Identity;

namespace Zebda.Api.IntegrationTests.Cart;

/// <summary>P3 AC 6–9: cart scope, quote lines, promo-code statuses and the end-to-end quote with DB promotions/settings.</summary>
[Collection(ApiCollection.Name)]
public class CartQuoteTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AdminToken_Gets401_BlockedCustomer_Gets403()
    {
        var admin = await factory.SuperAdminClientAsync();
        (await admin.GetAsync("/api/v1/cart", Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        var session = await factory.SignInCompleteCustomerAsync();
        await factory.SetCustomerStatusAsync(session.CustomerId, CustomerStatus.Blocked);
        var response = await factory.Client(session.AccessToken).GetAsync("/api/v1/cart", Ct);
        await response.ShouldBeProblemAsync(HttpStatusCode.Forbidden, "customer.blocked");
    }

    [Fact]
    public async Task EmptyCart_IsAnEmptyQuote()
    {
        var customer = await factory.CustomerClientAsync();

        var quote = await customer.GetCartAsync();

        quote.GetProperty("lines").GetArrayLength().ShouldBe(0);
        quote.Long("subtotal").ShouldBe(0);
        quote.Long("discountTotal").ShouldBe(0);
        quote.Long("creditAvailable").ShouldBe(0);
        quote.Long("deliveryFee").ShouldBe(0);
        quote.Long("total").ShouldBe(0);
        quote.GetProperty("meetsMinimumOrder").GetBoolean().ShouldBeFalse();
        quote.GetProperty("canCheckout").GetBoolean().ShouldBeFalse();
        quote.GetProperty("promoCode").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Fact]
    public async Task Lines_ReportAvailability_AndIssueLinesAreNotPriced()
    {
        var admin = await factory.SuperAdminClientAsync();
        var category = await admin.CreateCategoryIdAsync();
        var (_, available) = await admin.PublishProductAsync(category, price: 20000, stock: 50);
        var (_, low) = await admin.PublishProductAsync(category, price: 1000, stock: 3);
        var (_, insufficient) = await admin.PublishProductAsync(category, price: 1000, stock: 4);
        var (_, outOfStock) = await admin.PublishProductAsync(category, price: 1000, stock: 2);
        var (_, unavailable) = await admin.PublishProductAsync(category, price: 1000, stock: 5);
        var customer = await factory.CustomerClientAsync();
        foreach (var (variant, quantity) in new[] { (available, 1), (low, 2), (insufficient, 4), (outOfStock, 1), (unavailable, 1) })
        {
            await customer.SetItemOkAsync(variant, quantity);
        }

        (await admin.AdjustStockAsync(insufficient, -2, "Damaged")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await admin.AdjustStockAsync(outOfStock, -2, "Damaged")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await admin.PostAsync($"/api/v1/admin/variants/{unavailable}/deactivate", null, Ct)).IsSuccessStatusCode.ShouldBeTrue();

        var quote = await customer.GetCartAsync();
        var raw = quote.GetRawText();

        var lines = quote.GetProperty("lines").EnumerateArray().ToList();
        lines.Select(l => l.GetProperty("variantId").GetGuid()).ShouldBe([available, low, insufficient, outOfStock, unavailable]);
        lines.Select(l => l.GetProperty("availability").GetString()).ShouldBe(["Available", "LowStock", "InsufficientStock", "OutOfStock", "Unavailable"]);
        lines.Select(l => l.GetProperty("issue").ValueKind == JsonValueKind.Null ? null : l.GetProperty("issue").GetProperty("code").GetString())
            .ShouldBe([null, null, "cart.item_out_of_stock", "cart.item_out_of_stock", "cart.item_unavailable"]);
        lines.Where(l => l.GetProperty("issue").ValueKind != JsonValueKind.Null)
            .ShouldAllBe(l => ProblemAssertions.IsArabic(l.GetProperty("issue").GetProperty("message").GetString()));
        lines[2].Long("lineSubtotal").ShouldBe(4000);
        quote.Long("subtotal").ShouldBe(22000);
        quote.GetProperty("canCheckout").GetBoolean().ShouldBeFalse();
        raw.ShouldNotContain("availableQuantity");
        raw.ShouldNotContain("stockQty");

        foreach (var variant in new[] { insufficient, outOfStock, unavailable })
        {
            (await customer.DeleteAsync($"/api/v1/cart/items/{variant}", Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        var clean = await customer.GetCartAsync();
        clean.GetProperty("canCheckout").GetBoolean().ShouldBeTrue();
        clean.GetProperty("lines")[0].GetProperty("imageUrl").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Fact]
    public async Task SalePrice_AppliesOnlyInsideItsWindow()
    {
        var admin = await factory.SuperAdminClientAsync();
        var category = await admin.CreateCategoryIdAsync();
        // Within the 15-minute access-token lifetime, so the frozen clock still accepts the token.
        var starts = DateTimeOffset.UtcNow.AddMinutes(4);
        var ends = starts.AddMinutes(4);
        var (_, variant) = await admin.PublishProductAsync(category, price: 3500, salePrice: 3200, saleStartsAt: starts, saleEndsAt: ends);
        var customer = await factory.CustomerClientAsync();
        await customer.SetItemOkAsync(variant, 1);

        using (factory.Clock.Freeze(starts.AddTicks(-TimeSpan.TicksPerSecond)))
        {
            (await customer.GetCartAsync()).GetProperty("lines")[0].GetProperty("unitSalePrice").ValueKind.ShouldBe(JsonValueKind.Null);
        }

        using (factory.Clock.Freeze(starts))
        {
            var line = (await customer.GetCartAsync()).GetProperty("lines")[0];
            line.Long("unitSalePrice").ShouldBe(3200);
            line.Long("lineSubtotal").ShouldBe(3200);
        }

        using (factory.Clock.Freeze(ends))
        {
            (await customer.GetCartAsync()).GetProperty("lines")[0].GetProperty("unitSalePrice").ValueKind.ShouldBe(JsonValueKind.Null);
        }
    }

    [Fact]
    public async Task EndToEnd_MatchesTheEngineExample_AndFollowsLiveChanges()
    {
        var admin = await factory.SuperAdminClientAsync();
        var dairy = await admin.CreateCategoryIdAsync();
        var (_, variant) = await admin.PublishProductAsync(dairy, price: 3500, salePrice: 3200, stock: 10);
        var promotion = await admin.LivePromotionAsync(PricingTestHelpers.PromotionBody(name: "خصم ١٠٪ على الألبان", scope: "Category", targetIds: [dairy], value: 1000));
        var code = await admin.LivePromoCodeAsync(PricingTestHelpers.PromoCodeBody(code: Code(), value: 1000));
        await admin.LivePromotionAsync(PricingTestHelpers.PromotionBody(scope: "Category", targetIds: [dairy], value: 5000, startsAt: DateTimeOffset.UtcNow.AddDays(2)));
        var customer = await factory.CustomerClientAsync();
        await customer.SetItemOkAsync(variant, 2);

        try
        {
            var quote = await customer.QuoteAsync(code);

            quote.Long("subtotal").ShouldBe(6400);
            var discounts = quote.GetProperty("discounts").EnumerateArray().ToList();
            discounts.Select(d => (d.GetProperty("source").GetString(), d.Long("amount"))).ShouldBe([("Promotion", 640L), ("PromoCode", 576L)]);
            discounts[0].GetProperty("sourceId").GetGuid().ShouldBe(promotion);
            discounts[0].GetProperty("label").GetString().ShouldBe("خصم ١٠٪ على الألبان");
            quote.Long("discountTotal").ShouldBe(1216);
            quote.Long("deliveryFee").ShouldBe(2500);
            quote.Long("freeDeliveryThreshold").ShouldBe(50000);
            quote.Long("freeDeliveryRemaining").ShouldBe(44816);
            quote.Long("total").ShouldBe(7684);
            quote.Long("minimumOrder").ShouldBe(15000);
            quote.GetProperty("promoCode").GetProperty("status").GetString().ShouldBe("Applied");
            quote.GetProperty("canCheckout").GetBoolean().ShouldBeFalse();

            await admin.LifecycleAsync("promotions", promotion, "pause");
            (await customer.QuoteAsync(code)).Long("discountTotal").ShouldBe(640);

            var settings = await admin.SendJsonAsync(HttpMethod.Put, "/api/v1/admin/settings/delivery", new { flatFee = 1000, freeThreshold = 50000, minOrder = 5000 }, "\"0\"");
            settings.StatusCode.ShouldBe(HttpStatusCode.OK);
            var after = await customer.GetCartAsync();
            after.Long("deliveryFee").ShouldBe(1000);
            after.GetProperty("canCheckout").GetBoolean().ShouldBeTrue();
        }
        finally
        {
            await factory.ResetSettingsAsync();
        }
    }

    [Fact]
    public async Task PromoCode_Statuses()
    {
        var admin = await factory.SuperAdminClientAsync();
        var category = await admin.CreateCategoryIdAsync();
        var (_, variant) = await admin.PublishProductAsync(category, price: 10000, stock: 10);
        var customer = await factory.CustomerClientAsync();
        await customer.SetItemOkAsync(variant, 1);

        async Task<string> StatusOf(string? code) =>
            (await customer.QuoteAsync(code)).GetProperty("promoCode").GetProperty("status").GetString()!;

        (await StatusOf("NOPE" + Code())).ShouldBe("Invalid");

        var draft = (await admin.CreatePromoCodeAsync(PricingTestHelpers.PromoCodeBody(code: Code()))).GetProperty("code").GetString()!;
        (await StatusOf(draft)).ShouldBe("Invalid");

        var paused = await admin.CreatePromoCodeAsync(PricingTestHelpers.PromoCodeBody(code: Code()));
        await admin.LifecycleAsync("promo-codes", paused.GetProperty("id").GetGuid(), "activate");
        await admin.LifecycleAsync("promo-codes", paused.GetProperty("id").GetGuid(), "pause");
        (await StatusOf(paused.GetProperty("code").GetString())).ShouldBe("Invalid");

        var ended = await admin.CreatePromoCodeAsync(PricingTestHelpers.PromoCodeBody(code: Code()));
        await admin.LifecycleAsync("promo-codes", ended.GetProperty("id").GetGuid(), "end");
        (await StatusOf(ended.GetProperty("code").GetString())).ShouldBe("Invalid");

        var future = await admin.LivePromoCodeAsync(PricingTestHelpers.PromoCodeBody(code: Code(), startsAt: DateTimeOffset.UtcNow.AddDays(1)));
        (await StatusOf(future)).ShouldBe("Invalid");

        var endsAt = DateTimeOffset.UtcNow.AddMinutes(5);
        var expiring = await admin.LivePromoCodeAsync(PricingTestHelpers.PromoCodeBody(code: Code(), endsAt: endsAt));
        using (factory.Clock.Freeze(endsAt))
        {
            (await StatusOf(expiring)).ShouldBe("Invalid");
        }

        var total = await admin.CreatePromoCodeAsync(PricingTestHelpers.PromoCodeBody(code: Code(), usageLimitTotal: 5));
        await admin.LifecycleAsync("promo-codes", total.GetProperty("id").GetGuid(), "activate");
        await factory.ExecuteAsync($"UPDATE pricing.promo_codes SET times_redeemed = 5 WHERE id = '{total.GetProperty("id").GetGuid()}'");
        (await StatusOf(total.GetProperty("code").GetString())).ShouldBe("LimitReached");

        var perCustomer = await admin.CreatePromoCodeAsync(PricingTestHelpers.PromoCodeBody(code: Code(), usageLimitPerCustomer: 1));
        var perCustomerId = perCustomer.GetProperty("id").GetGuid();
        await admin.LifecycleAsync("promo-codes", perCustomerId, "activate");
        var session = await factory.SignInCompleteCustomerAsync();
        var repeat = factory.Client(session.AccessToken);
        await repeat.SetItemOkAsync(variant, 1);
        await factory.ExecuteAsync(
            $"INSERT INTO pricing.promo_code_redemptions VALUES ('{Guid.CreateVersion7()}', '{perCustomerId}', '{session.CustomerId}', '{Guid.CreateVersion7()}', 100, 'Applied', now())");
        (await repeat.QuoteAsync(perCustomer.GetProperty("code").GetString())).GetProperty("promoCode").GetProperty("status").GetString().ShouldBe("LimitReached");
        await factory.ExecuteAsync($"UPDATE pricing.promo_code_redemptions SET status = 'Reversed' WHERE promo_code_id = '{perCustomerId}'");
        (await repeat.QuoteAsync(perCustomer.GetProperty("code").GetString())).GetProperty("promoCode").GetProperty("status").GetString().ShouldBe("Applied");

        var minimum = await admin.LivePromoCodeAsync(PricingTestHelpers.PromoCodeBody(code: Code(), minSubtotal: 10001));
        (await StatusOf(minimum)).ShouldBe("NotApplicable");

        var applied = await admin.LivePromoCodeAsync(PricingTestHelpers.PromoCodeBody(code: "ZB" + Digits()));
        var quote = await customer.QuoteAsync(applied);
        quote.GetProperty("promoCode").GetProperty("status").GetString().ShouldBe("Applied");
        quote.GetProperty("discounts").EnumerateArray().Single().GetProperty("source").GetString().ShouldBe("PromoCode");

        var spaced = $" {applied[..2].ToLowerInvariant()} {applied[2..]} ";
        (await StatusOf(spaced)).ShouldBe("Applied");
        var arabicDigits = applied[..2] + string.Concat(applied[2..].Select(c => (char)('٠' + (c - '0'))));
        var normalized = await customer.QuoteAsync(arabicDigits);
        normalized.GetProperty("promoCode").GetProperty("code").GetString().ShouldBe(applied);
        normalized.GetProperty("promoCode").GetProperty("status").GetString().ShouldBe("Applied");

        (await customer.QuoteAsync(null)).GetProperty("promoCode").ValueKind.ShouldBe(JsonValueKind.Null);

        var tooLong = await customer.PostAsJsonAsync("/api/v1/cart/quote", new { promoCode = new string('A', 41) }, Ct);
        var problem = await tooLong.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");
        problem.GetProperty("errors").TryGetProperty("promoCode", out _).ShouldBeTrue();
    }

    [Fact]
    public async Task PromoCode_NotCombinableWithABetterNonStackablePromotion()
    {
        var admin = await factory.SuperAdminClientAsync();
        var category = await admin.CreateCategoryIdAsync();
        var (productId, variant) = await admin.PublishProductAsync(category, price: 10000, stock: 10);
        await admin.LivePromotionAsync(PricingTestHelpers.PromotionBody(scope: "Product", targetIds: [productId], value: 2000, isStackable: false));
        var code = await admin.LivePromoCodeAsync(PricingTestHelpers.PromoCodeBody(code: Code(), value: 1500));
        var customer = await factory.CustomerClientAsync();
        await customer.SetItemOkAsync(variant, 1);

        var quote = await customer.QuoteAsync(code);

        quote.GetProperty("promoCode").GetProperty("status").GetString().ShouldBe("NotCombinable");
        quote.Long("discountTotal").ShouldBe(2000);
    }

    [Fact]
    public async Task NewCustomersOnly_IsNotApplicable_ForACustomerWithOrders()
    {
        var admin = await factory.SuperAdminClientAsync();
        var category = await admin.CreateCategoryIdAsync();
        var (_, variant) = await admin.PublishProductAsync(category, price: 10000, stock: 10);
        var code = await admin.LivePromoCodeAsync(PricingTestHelpers.PromoCodeBody(code: Code(), newCustomersOnly: true));

        var customer = await factory.CustomerClientAsync();
        await customer.SetItemOkAsync(variant, 1);
        (await customer.QuoteAsync(code)).GetProperty("promoCode").GetProperty("status").GetString().ShouldBe("Applied");

        await using var withOrders = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ICustomerOrderHistory>();
            services.AddScoped<ICustomerOrderHistory, AlwaysHasOrders>();
        }));
        var session = await factory.SignInCompleteCustomerAsync();
        var client = withOrders.CreateClient();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", session.AccessToken);
        await client.SetItemOkAsync(variant, 1);

        (await client.QuoteAsync(code)).GetProperty("promoCode").GetProperty("status").GetString().ShouldBe("NotApplicable");
    }

    private static string Digits() => Random.Shared.Next(10_000_000, 99_999_999).ToString(System.Globalization.CultureInfo.InvariantCulture);

    private static string Code() => "T" + Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();

    private sealed class AlwaysHasOrders : ICustomerOrderHistory
    {
        public Task<bool> HasNonCancelledOrderAsync(Guid customerId, CancellationToken cancellationToken) => Task.FromResult(true);

        public Task<IReadOnlySet<Guid>> GetCustomersWithDeliveredOrderAsync(IReadOnlyCollection<Guid> customerIds, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlySet<Guid>>(customerIds.ToHashSet());
    }
}
