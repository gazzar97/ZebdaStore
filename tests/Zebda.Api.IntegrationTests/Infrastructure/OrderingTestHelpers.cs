using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Zebda.Infrastructure.Platform;

namespace Zebda.Api.IntegrationTests.Infrastructure;

/// <summary>A signed-in customer with a complete profile and one delivery address.</summary>
public sealed record Buyer(CustomerSession Session, HttpClient Client, Guid AddressId)
{
    public Guid CustomerId => Session.CustomerId;
}

/// <summary>Checkout and order fixtures through the API (P4).</summary>
public static class OrderingTestHelpers
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static object AddressBody(string label = "البيت") => new
    {
        label,
        governorate = "القاهرة",
        cityArea = "مدينة نصر",
        street = "شارع عباس العقاد",
        building = "12",
        floor = "3",
        apartment = "7",
        landmark = "بجوار المسجد",
        latitude = 30.0561m,
        longitude = 31.3301m,
        isDefault = true,
    };

    public static async Task<Buyer> NewBuyerAsync(this ZebdaApiFactory factory, string fullName = "أحمد علي")
    {
        var session = await factory.SignInCompleteCustomerAsync(fullName);
        var client = factory.Client(session.AccessToken);
        var response = await client.PostAsJsonAsync("/api/v1/me/addresses", AddressBody(), Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync(Ct));
        return new Buyer(session, client, (await response.JsonAsync()).GetProperty("id").GetGuid());
    }

    /// <summary>An active product (own category) with one variant; prices well above the default minimum order.</summary>
    public static async Task<Guid> NewVariantAsync(this HttpClient admin, int stock = 50, long price = 10_000, long? salePrice = null)
    {
        var categoryId = await admin.CreateCategoryIdAsync();
        var (_, variantId) = await admin.PublishProductAsync(categoryId, price: price, salePrice: salePrice, stock: stock);
        return variantId;
    }

    public static Task<HttpResponseMessage> PlaceOrderAsync(
        this Buyer buyer,
        long? expectedTotal,
        string? promoCode = null,
        string? notes = null,
        Guid? key = null,
        Guid? addressId = null,
        bool? useCredit = null) =>
        buyer.Client.PlaceOrderAsync(addressId ?? buyer.AddressId, expectedTotal, promoCode, notes, key, useCredit);

    public static Task<HttpResponseMessage> PlaceOrderAsync(
        this HttpClient client,
        Guid? addressId,
        long? expectedTotal,
        string? promoCode = null,
        string? notes = null,
        Guid? key = null,
        bool? useCredit = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/orders")
        {
            Content = JsonContent.Create(new { addressId, promoCode, useCredit, notes, expectedTotal }),
        };
        request.Headers.Add("Idempotency-Key", (key ?? Guid.NewGuid()).ToString());
        return client.SendAsync(request, Ct);
    }

    /// <summary>Cart line(s) → quote → <c>POST /orders</c> with the quote's total; expects 201 and returns the body.</summary>
    public static async Task<JsonElement> CheckoutAsync(this Buyer buyer, Guid variantId, int quantity = 2, string? promoCode = null)
    {
        await buyer.Client.SetItemOkAsync(variantId, quantity);
        var quote = await buyer.Client.QuoteAsync(promoCode);
        var response = await buyer.PlaceOrderAsync(quote.Long("total"), promoCode);
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync(Ct));
        return await response.JsonAsync();
    }

    public static async Task<Guid> CheckoutIdAsync(this Buyer buyer, Guid variantId, int quantity = 2, string? promoCode = null) =>
        (await buyer.CheckoutAsync(variantId, quantity, promoCode)).GetProperty("orderId").GetGuid();

    /// <summary>Runs outbox batches until nothing is pending (handlers of the real modules included).</summary>
    public static async Task DrainOutboxAsync(this ZebdaApiFactory factory)
    {
        for (var i = 0; i < 20; i++)
        {
            await using var scope = factory.Services.CreateAsyncScope();
            if (await scope.ServiceProvider.GetRequiredService<OutboxProcessor>().ProcessBatchAsync(Ct) == 0)
            {
                return;
            }
        }
    }

    public static Task<HttpResponseMessage> AdminStatusAsync(this HttpClient admin, Guid orderId, string toStatus, string? reason = null) =>
        admin.PostAsJsonAsync($"/api/v1/admin/orders/{orderId}/status", new { toStatus, reason }, Ct);

    public static Task<HttpResponseMessage> AdminCancelAsync(this HttpClient admin, Guid orderId, string? reason = "العميل لا يرد") =>
        admin.PostAsJsonAsync($"/api/v1/admin/orders/{orderId}/cancel", new { reason }, Ct);

    public static Task<HttpResponseMessage> AdminReturnAsync(this HttpClient admin, Guid orderId, string? reason = "المنتج تالف") =>
        admin.PostAsJsonAsync($"/api/v1/admin/orders/{orderId}/return", new { reason }, Ct);

    public static Task<HttpResponseMessage> CustomerCancelAsync(this HttpClient customer, Guid orderId, string? reason = "غيرت رأيي") =>
        customer.PostAsJsonAsync($"/api/v1/orders/{orderId}/cancel", new { reason }, Ct);

    /// <summary>Moves an order forward through the given statuses (each 204).</summary>
    public static async Task AdvanceAsync(this HttpClient admin, Guid orderId, params string[] statuses)
    {
        foreach (var status in statuses)
        {
            var response = await admin.AdminStatusAsync(orderId, status);
            response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync(Ct));
        }
    }

    public static async Task<int> StockAsync(this ZebdaApiFactory factory, Guid variantId) =>
        (await factory.QueryAsync($"SELECT stock_qty FROM catalog.product_variants WHERE id = '{variantId}'", r => r.GetInt32(0))).Single();

    public static async Task<JsonElement> AdminOrderAsync(this HttpClient admin, Guid orderId)
    {
        var response = await admin.GetAsync($"/api/v1/admin/orders/{orderId}", Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        return await response.JsonAsync();
    }

    public static async Task<JsonElement> CustomerOrderAsync(this HttpClient customer, Guid orderId)
    {
        var response = await customer.GetAsync($"/api/v1/orders/{orderId}", Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        return await response.JsonAsync();
    }
}
