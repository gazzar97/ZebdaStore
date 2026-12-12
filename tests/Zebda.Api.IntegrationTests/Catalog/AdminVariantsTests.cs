using System.Net;
using System.Text.Json;
using Zebda.Api.IntegrationTests.Infrastructure;

namespace Zebda.Api.IntegrationTests.Catalog;

/// <summary>AC 16: variant creation, SKU, price rules, permissions and the <c>version</c> ETag.</summary>
[Collection(ApiCollection.Name)]
public class AdminVariantsTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<Guid> ProductAsync(HttpClient admin) => await admin.CreateProductAsync(await admin.CreateCategoryIdAsync());

    [Fact]
    public async Task Create_StartsAtZeroStock_WithUpperCaseSku()
    {
        var admin = await factory.SuperAdminClientAsync();
        var productId = await ProductAsync(admin);
        var sku = "milk-" + Guid.NewGuid().ToString("N")[..8];

        var response = await admin.PostVariantAsync(productId, price: 4500, sku: sku);

        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync(Ct));
        var body = await response.JsonAsync();
        var id = body.GetProperty("id").GetGuid();
        response.Headers.Location!.ToString().ShouldBe($"/api/v1/admin/variants/{id}");
        response.ETag().ShouldBe("\"0\"");
        body.GetProperty("stockQty").GetInt32().ShouldBe(0);
        body.GetProperty("stockStatus").GetString().ShouldBe("OutOfStock");
        body.GetProperty("sku").GetString().ShouldBe(sku.ToUpperInvariant());
        body.GetProperty("isActive").GetBoolean().ShouldBeTrue();

        await (await admin.PostVariantAsync(productId, sku: sku.ToUpperInvariant())).ShouldBeProblemAsync(HttpStatusCode.Conflict, "catalog.sku_taken");
        await (await admin.PostVariantAsync(Guid.NewGuid())).ShouldBeProblemAsync(HttpStatusCode.NotFound, "common.not_found");
        var get = await admin.GetAsync($"/api/v1/admin/variants/{id}", Ct);
        get.StatusCode.ShouldBe(HttpStatusCode.OK);
        get.ETag().ShouldBe("\"0\"");
        await (await admin.GetAsync($"/api/v1/admin/variants/{Guid.NewGuid()}", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "common.not_found");
    }

    [Theory]
    [InlineData(4500L, 4500L, false, false, "salePrice")]
    [InlineData(4500L, null, true, false, "saleStartsAt")]
    [InlineData(4500L, 4000L, true, true, "saleEndsAt")]
    [InlineData(0L, null, false, false, "price")]
    [InlineData(100_000_001L, null, false, false, "price")]
    public async Task PriceRules_AreValidated(long price, long? salePrice, bool withStart, bool startAfterEnd, string field)
    {
        var admin = await factory.SuperAdminClientAsync();
        var productId = await ProductAsync(admin);
        var now = DateTimeOffset.UtcNow;
        DateTimeOffset? start = withStart ? now.AddDays(startAfterEnd ? 2 : 1) : null;
        DateTimeOffset? end = startAfterEnd ? now.AddDays(1) : null;

        var problem = await (await admin.PostVariantAsync(productId, price, salePrice, start, end)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");

        problem.GetProperty("errors").TryGetProperty(field, out _).ShouldBeTrue(problem.ToString());
    }

    [Fact]
    public async Task Create_NeedsWriteAndPricing_PriceNeedsPricingOnly()
    {
        var admin = await factory.SuperAdminClientAsync();
        var productId = await ProductAsync(admin);
        var variantId = await admin.CreateVariantAsync(productId);
        var writeOnly = await factory.AdminClientAsync(await RoleWithAsync("catalog.read", "catalog.write"));
        var pricingOnly = await factory.AdminClientAsync(await RoleWithAsync("catalog.read", "catalog.pricing"));

        await (await writeOnly.PostVariantAsync(productId)).ShouldBeProblemAsync(HttpStatusCode.Forbidden, "common.forbidden");
        await (await pricingOnly.PostVariantAsync(productId)).ShouldBeProblemAsync(HttpStatusCode.Forbidden, "common.forbidden");

        var etag = (await admin.GetAsync($"/api/v1/admin/variants/{variantId}", Ct)).ETag();
        var priced = await pricingOnly.SendJsonAsync(HttpMethod.Put, $"/api/v1/admin/variants/{variantId}/price", new { price = 5000, salePrice = 4200 }, etag);
        priced.StatusCode.ShouldBe(HttpStatusCode.OK, await priced.Content.ReadAsStringAsync(Ct));
        var body = await priced.JsonAsync();
        body.GetProperty("price").GetInt64().ShouldBe(5000);
        body.GetProperty("salePrice").GetInt64().ShouldBe(4200);
        body.GetProperty("isSaleActive").GetBoolean().ShouldBeTrue();
        priced.ETag().ShouldNotBe(etag);
        await (await writeOnly.SendJsonAsync(HttpMethod.Put, $"/api/v1/admin/variants/{variantId}/price", new { price = 5000 }, priced.ETag()))
            .ShouldBeProblemAsync(HttpStatusCode.Forbidden, "common.forbidden");
        var invalid = await (await admin.SendJsonAsync(HttpMethod.Put, $"/api/v1/admin/variants/{variantId}/price", new { price = 5000, salePrice = 6000 }, priced.ETag()))
            .ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");
        invalid.GetProperty("errors").TryGetProperty("salePrice", out _).ShouldBeTrue();
    }

    [Fact]
    public async Task StockAdjustment_DoesNotInvalidateTheETag_ButAnotherEditDoes()
    {
        var admin = await factory.SuperAdminClientAsync();
        var other = await factory.SuperAdminClientAsync();
        var productId = await ProductAsync(admin);
        var variantId = await admin.CreateVariantAsync(productId);
        var get = await admin.GetAsync($"/api/v1/admin/variants/{variantId}", Ct);
        var etag = get.ETag();
        var current = await get.JsonAsync();

        (await other.AdjustStockAsync(variantId, 24, "Restock")).StatusCode.ShouldBe(HttpStatusCode.OK);

        object Edit(string name) => new { name, sku = current.GetProperty("sku").GetString(), lowStockThreshold = 3, maxPerOrder = 6, sortOrder = 2 };
        await (await admin.SendJsonAsync(HttpMethod.Put, $"/api/v1/admin/variants/{variantId}", Edit("١ كجم"))).ShouldBeProblemAsync(HttpStatusCode.PreconditionRequired, "common.precondition_required");
        var updated = await admin.SendJsonAsync(HttpMethod.Put, $"/api/v1/admin/variants/{variantId}", Edit("١ كجم"), etag);
        updated.StatusCode.ShouldBe(HttpStatusCode.OK, await updated.Content.ReadAsStringAsync(Ct));
        var body = await updated.JsonAsync();
        body.GetProperty("stockQty").GetInt32().ShouldBe(24);
        body.GetProperty("maxPerOrder").GetInt32().ShouldBe(6);
        body.GetProperty("lowStockThreshold").GetInt32().ShouldBe(3);
        updated.ETag().ShouldBe("\"1\"");

        (await other.SendJsonAsync(HttpMethod.Put, $"/api/v1/admin/variants/{variantId}", Edit("٢ كجم"), updated.ETag())).StatusCode.ShouldBe(HttpStatusCode.OK);
        await (await admin.SendJsonAsync(HttpMethod.Put, $"/api/v1/admin/variants/{variantId}", Edit("٣ كجم"), updated.ETag()))
            .ShouldBeProblemAsync(HttpStatusCode.PreconditionFailed, "common.precondition_failed");
        await (await admin.SendJsonAsync(HttpMethod.Put, $"/api/v1/admin/variants/{variantId}/price", new { price = 100 }, updated.ETag()))
            .ShouldBeProblemAsync(HttpStatusCode.PreconditionFailed, "common.precondition_failed");
    }

    [Fact]
    public async Task Update_RejectsDuplicateSku_AndActivationIsIdempotent()
    {
        var admin = await factory.SuperAdminClientAsync();
        var productId = await ProductAsync(admin);
        var takenSku = "DUP-" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        await admin.CreateVariantAsync(productId, sku: takenSku);
        var variantId = await admin.CreateVariantAsync(productId);
        var etag = (await admin.GetAsync($"/api/v1/admin/variants/{variantId}", Ct)).ETag();

        await (await admin.SendJsonAsync(HttpMethod.Put, $"/api/v1/admin/variants/{variantId}", new { name = "عبوة", sku = takenSku.ToLowerInvariant(), lowStockThreshold = 5, sortOrder = 0 }, etag))
            .ShouldBeProblemAsync(HttpStatusCode.Conflict, "catalog.sku_taken");

        for (var i = 0; i < 2; i++)
        {
            (await admin.PostAsync($"/api/v1/admin/variants/{variantId}/deactivate", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        (await (await admin.GetAsync($"/api/v1/admin/variants/{variantId}", Ct)).JsonAsync()).GetProperty("isActive").GetBoolean().ShouldBeFalse();
        (await admin.PostAsync($"/api/v1/admin/variants/{variantId}/activate", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await (await admin.GetAsync($"/api/v1/admin/variants/{variantId}", Ct)).JsonAsync()).GetProperty("isActive").GetBoolean().ShouldBeTrue();
        await (await admin.PostAsync($"/api/v1/admin/variants/{Guid.NewGuid()}/activate", null, Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "common.not_found");
    }

    private async Task<string> RoleWithAsync(params string[] permissions)
    {
        var admin = await factory.SuperAdminClientAsync();
        var name = "role-" + Guid.NewGuid().ToString("N")[..8];
        var response = await admin.SendJsonAsync(HttpMethod.Post, "/api/v1/admin/roles", new { name, description = "دور اختبار", permissions });
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync(Ct));
        return name;
    }
}
