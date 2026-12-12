using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Zebda.Api.IntegrationTests.Infrastructure;

/// <summary>Cart, promotion, promo-code and settings fixtures through the API.</summary>
public static class PricingTestHelpers
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static async Task<HttpClient> CustomerClientAsync(this ZebdaApiFactory factory) =>
        factory.Client((await factory.SignInCompleteCustomerAsync()).AccessToken);

    public static Task<HttpResponseMessage> SetItemAsync(this HttpClient customer, Guid variantId, int quantity) =>
        customer.PutAsJsonAsync($"/api/v1/cart/items/{variantId}", new { quantity }, Ct);

    public static async Task SetItemOkAsync(this HttpClient customer, Guid variantId, int quantity)
    {
        var response = await customer.SetItemAsync(variantId, quantity);
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync(Ct));
    }

    public static async Task<JsonElement> GetCartAsync(this HttpClient customer)
    {
        var response = await customer.GetAsync("/api/v1/cart", Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        return await response.JsonAsync();
    }

    public static async Task<JsonElement> QuoteAsync(this HttpClient customer, string? promoCode = null, bool? useCredit = null)
    {
        var response = await customer.PostAsJsonAsync("/api/v1/cart/quote", new { promoCode, useCredit }, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        return await response.JsonAsync();
    }

    public static object PromotionBody(
        string? name = null,
        string scope = "Cart",
        Guid[]? targetIds = null,
        string discountType = "Percent",
        long value = 1000,
        long? minSubtotal = null,
        long? maxDiscount = null,
        DateTimeOffset? startsAt = null,
        DateTimeOffset? endsAt = null,
        int priority = 10,
        bool isStackable = true) =>
        new
        {
            name = name ?? CatalogTestHelpers.Unique("عرض"),
            scope,
            targetIds = targetIds ?? [],
            discountType,
            value,
            minSubtotal,
            maxDiscount,
            startsAt = startsAt ?? DateTimeOffset.UtcNow.AddDays(-1),
            endsAt,
            priority,
            isStackable,
        };

    public static object PromoCodeBody(
        string? code = null,
        string discountType = "Percent",
        long value = 1000,
        long? minSubtotal = null,
        long? maxDiscount = null,
        int? usageLimitTotal = null,
        int usageLimitPerCustomer = 1,
        bool newCustomersOnly = false,
        DateTimeOffset? startsAt = null,
        DateTimeOffset? endsAt = null,
        bool isStackable = true) =>
        new
        {
            code,
            discountType,
            value,
            minSubtotal,
            maxDiscount,
            usageLimitTotal,
            usageLimitPerCustomer,
            newCustomersOnly,
            startsAt = startsAt ?? DateTimeOffset.UtcNow.AddDays(-1),
            endsAt,
            isStackable,
        };

    public static async Task<JsonElement> CreatePromotionAsync(this HttpClient admin, object body)
    {
        var response = await admin.PostAsJsonAsync("/api/v1/admin/promotions", body, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync(Ct));
        return await response.JsonAsync();
    }

    public static async Task<JsonElement> CreatePromoCodeAsync(this HttpClient admin, object body)
    {
        var response = await admin.PostAsJsonAsync("/api/v1/admin/promo-codes", body, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync(Ct));
        return await response.JsonAsync();
    }

    /// <summary><c>POST {resource}/{id}/{action}</c> expecting 204.</summary>
    public static async Task LifecycleAsync(this HttpClient admin, string resource, Guid id, string action)
    {
        var response = await admin.PostAsync($"/api/v1/admin/{resource}/{id}/{action}", null, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync(Ct));
    }

    /// <summary>A live (Active, inside its window) promotion.</summary>
    public static async Task<Guid> LivePromotionAsync(this HttpClient admin, object body)
    {
        var id = (await admin.CreatePromotionAsync(body)).GetProperty("id").GetGuid();
        await admin.LifecycleAsync("promotions", id, "activate");
        return id;
    }

    public static async Task<string> LivePromoCodeAsync(this HttpClient admin, object body)
    {
        var created = await admin.CreatePromoCodeAsync(body);
        await admin.LifecycleAsync("promo-codes", created.GetProperty("id").GetGuid(), "activate");
        return created.GetProperty("code").GetString()!;
    }

    /// <summary>Back to the 05 §3.9 defaults (other tests share the database).</summary>
    public static Task ResetSettingsAsync(this ZebdaApiFactory factory) => factory.ExecuteAsync("DELETE FROM platform.app_settings");

    /// <summary>Ends every promotion so a test's Cart-scope promotions cannot leak into other tests.</summary>
    public static Task EndAllPromotionsAsync(this ZebdaApiFactory factory) =>
        factory.ExecuteAsync("UPDATE pricing.promotions SET status = 'Ended' WHERE status <> 'Ended'; UPDATE pricing.promo_codes SET status = 'Ended' WHERE status <> 'Ended'");

    public static long Long(this JsonElement element, string property) => element.GetProperty(property).GetInt64();
}
