using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace Zebda.Api.IntegrationTests.Infrastructure;

/// <summary>Catalogue fixtures built through the admin API (no shortcuts around the business rules).</summary>
public static class CatalogTestHelpers
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>A unique, valid category/product name suffix (hex, so names stay ≤ 50 characters).</summary>
    public static string Unique(string prefix) => $"{prefix} {Guid.NewGuid().ToString("N")[..8]}";

    public static async Task<HttpClient> SuperAdminClientAsync(this ZebdaApiFactory factory) =>
        factory.Client((await factory.SignInSuperAdminAsync()).AccessToken);

    public static async Task<HttpClient> AdminClientAsync(this ZebdaApiFactory factory, params string[] roles) =>
        factory.Client((await factory.SignInAdminAsync(await factory.CreateAdminAsync(roles))).AccessToken);

    public static async Task<JsonElement> CreateCategoryAsync(this HttpClient admin, string? name = null, Guid? parentId = null, string? slug = null, Guid? imageId = null)
    {
        var response = await admin.PostAsJsonAsync("/api/v1/admin/categories", new { name = name ?? Unique("قسم"), slug, parentId, imageId }, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync(Ct));
        return await response.JsonAsync();
    }

    public static async Task<Guid> CreateCategoryIdAsync(this HttpClient admin, string? name = null, Guid? parentId = null) =>
        (await admin.CreateCategoryAsync(name, parentId)).GetProperty("id").GetGuid();

    public static async Task<Guid> CreateProductAsync(this HttpClient admin, Guid categoryId, string? name = null, string? description = null)
    {
        var response = await admin.PostAsJsonAsync("/api/v1/admin/products", new { name = name ?? Unique("منتج"), categoryId, description }, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync(Ct));
        return (await response.JsonAsync()).GetProperty("id").GetGuid();
    }

    public static async Task<HttpResponseMessage> PostVariantAsync(
        this HttpClient admin,
        Guid productId,
        long price = 4500,
        long? salePrice = null,
        DateTimeOffset? saleStartsAt = null,
        DateTimeOffset? saleEndsAt = null,
        string? sku = null,
        string name = "٥٠٠ جم",
        int lowStockThreshold = 5,
        int? maxPerOrder = null) =>
        await admin.PostAsJsonAsync(
            $"/api/v1/admin/products/{productId}/variants",
            new { name, sku = sku ?? "T-" + Guid.NewGuid().ToString("N")[..12], price, salePrice, saleStartsAt, saleEndsAt, lowStockThreshold, maxPerOrder },
            Ct);

    public static async Task<Guid> CreateVariantAsync(
        this HttpClient admin,
        Guid productId,
        long price = 4500,
        long? salePrice = null,
        DateTimeOffset? saleStartsAt = null,
        DateTimeOffset? saleEndsAt = null,
        int stock = 0,
        int lowStockThreshold = 5,
        string? sku = null)
    {
        var response = await admin.PostVariantAsync(productId, price, salePrice, saleStartsAt, saleEndsAt, sku, lowStockThreshold: lowStockThreshold);
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync(Ct));
        var id = (await response.JsonAsync()).GetProperty("id").GetGuid();
        if (stock > 0)
        {
            (await admin.AdjustStockAsync(id, stock, "Restock")).StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        return id;
    }

    public static Task<HttpResponseMessage> AdjustStockAsync(this HttpClient admin, Guid variantId, int delta, string reason, string? note = null, Guid? key = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/admin/variants/{variantId}/stock-adjustments")
        {
            Content = JsonContent.Create(new { delta, reason, note }),
        };
        request.Headers.Add("Idempotency-Key", (key ?? Guid.NewGuid()).ToString());
        return admin.SendAsync(request, Ct);
    }

    public static async Task ActivateProductAsync(this HttpClient admin, Guid productId)
    {
        var response = await admin.PostAsync($"/api/v1/admin/products/{productId}/activate", null, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync(Ct));
    }

    /// <summary>An active product with one variant (stock and price as given) in <paramref name="categoryId"/>.</summary>
    public static async Task<(Guid ProductId, Guid VariantId)> PublishProductAsync(
        this HttpClient admin,
        Guid categoryId,
        string? name = null,
        long price = 4500,
        long? salePrice = null,
        DateTimeOffset? saleStartsAt = null,
        DateTimeOffset? saleEndsAt = null,
        int stock = 10)
    {
        var productId = await admin.CreateProductAsync(categoryId, name);
        var variantId = await admin.CreateVariantAsync(productId, price, salePrice, saleStartsAt, saleEndsAt, stock);
        await admin.ActivateProductAsync(productId);
        return (productId, variantId);
    }

    public static async Task<HttpResponseMessage> UploadImageAsync(this HttpClient admin, byte[] bytes, string fileName = "photo.jpg", string contentType = "image/jpeg")
    {
        using var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        form.Add(file, "file", fileName);
        return await admin.PostAsync("/api/v1/admin/images", form, Ct);
    }

    public static async Task<Guid> UploadImageIdAsync(this HttpClient admin, byte[]? bytes = null)
    {
        var response = await admin.UploadImageAsync(bytes ?? TestImages.UniqueJpeg());
        response.StatusCode.ShouldBeOneOf(HttpStatusCode.Created, HttpStatusCode.OK);
        return (await response.JsonAsync()).GetProperty("imageId").GetGuid();
    }

    /// <summary>Public listing ids for a query string (anonymous).</summary>
    public static async Task<List<Guid>> PublicProductIdsAsync(this ZebdaApiFactory factory, string query)
    {
        var response = await factory.Client().GetAsync("/api/v1/products?" + query, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        return (await response.JsonAsync()).GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetGuid()).ToList();
    }

    public static string Q(string value) => Uri.EscapeDataString(value);
}
