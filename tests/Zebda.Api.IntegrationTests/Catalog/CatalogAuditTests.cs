using System.Net;
using Zebda.Api.IntegrationTests.Infrastructure;

namespace Zebda.Api.IntegrationTests.Catalog;

/// <summary>AC 19: catalog writes are audited (but not stock quantities nor rendition bytes).</summary>
[Collection(ApiCollection.Name)]
public class CatalogAuditTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task CatalogWrites_ProduceAuditRows_StockOnlyAMovement()
    {
        var session = await factory.SignInSuperAdminAsync();
        var admin = factory.Client(session.AccessToken);
        var image = await admin.UploadImageIdAsync();
        var category = await admin.CreateCategoryIdAsync();
        var productId = await admin.CreateProductAsync(category);
        var productETag = (await admin.GetAsync($"/api/v1/admin/products/{productId}", Ct)).ETag();
        (await admin.SendJsonAsync(HttpMethod.Put, $"/api/v1/admin/products/{productId}", new { name = "اسم معدل", categoryId = category }, productETag))
            .StatusCode.ShouldBe(HttpStatusCode.OK);
        var variantId = await admin.CreateVariantAsync(productId);
        var variantETag = (await admin.GetAsync($"/api/v1/admin/variants/{variantId}", Ct)).ETag();
        (await admin.SendJsonAsync(HttpMethod.Put, $"/api/v1/admin/variants/{variantId}/price", new { price = 999 }, variantETag)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await admin.SendJsonAsync(HttpMethod.Put, $"/api/v1/admin/products/{productId}/images", new { imageIds = new[] { image } })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await admin.SendJsonAsync(HttpMethod.Put, $"/api/v1/admin/products/{productId}/images", new { imageIds = Array.Empty<Guid>() })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var before = await CountVariantAuditAsync(variantId);
        (await admin.AdjustStockAsync(variantId, 7, "Restock")).StatusCode.ShouldBe(HttpStatusCode.OK);

        var rows = await factory.QueryAsync(
            $"SELECT action, entity_id, coalesce(after::text, '') || coalesce(before::text, '') FROM platform.audit_logs WHERE admin_user_id = '{session.Account.Id}'",
            r => (Action: r.GetString(0), EntityId: r.GetString(1), Data: r.GetString(2)));

        rows.ShouldContain(r => r.Action == "catalog_image.create" && r.EntityId == image.ToString());
        rows.ShouldContain(r => r.Action == "category.create" && r.EntityId == category.ToString());
        rows.ShouldContain(r => r.Action == "product.create" && r.EntityId == productId.ToString());
        rows.ShouldContain(r => r.Action == "product.update" && r.EntityId == productId.ToString());
        rows.ShouldContain(r => r.Action == "product_variant.create" && r.EntityId == variantId.ToString());
        rows.ShouldContain(r => r.Action == "product_variant.update" && r.EntityId == variantId.ToString());
        rows.ShouldContain(r => r.Action == "product_image.create");
        rows.ShouldContain(r => r.Action == "product_image.delete");
        rows.ShouldNotContain(r => r.Action.StartsWith("catalog_image_rendition", StringComparison.Ordinal) || r.Action.StartsWith("stock_movement", StringComparison.Ordinal));
        rows.ShouldAllBe(r => !r.Data.Contains("webp", StringComparison.OrdinalIgnoreCase));
        (await CountVariantAuditAsync(variantId)).ShouldBe(before);
        (await factory.QueryAsync($"SELECT count(*) FROM catalog.stock_movements WHERE variant_id = '{variantId}'", r => r.GetInt64(0))).Single().ShouldBe(1);
    }

    private async Task<long> CountVariantAuditAsync(Guid variantId) =>
        (await factory.QueryAsync($"SELECT count(*) FROM platform.audit_logs WHERE entity_id = '{variantId}'", r => r.GetInt64(0))).Single();
}
