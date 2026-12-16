using System.Net;
using Zebda.Api.IntegrationTests.Infrastructure;

namespace Zebda.Api.IntegrationTests.Ordering;

/// <summary>P4 AC 18 (P2 follow-ups): admin stock ceiling, 64-bit <c>totalStock</c>, order reasons in the movements list.</summary>
[Collection(ApiCollection.Name)]
public class StockCeilingTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Adjustment_MayReachButNotPassTheCeiling()
    {
        var admin = await factory.SuperAdminClientAsync();
        var variantId = await admin.NewVariantAsync(stock: 0);
        await factory.ExecuteAsync($"UPDATE catalog.product_variants SET stock_qty = 99999999 WHERE id = '{variantId}'");

        var over = await (await admin.AdjustStockAsync(variantId, 2, "Restock")).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");
        over.GetProperty("errors").GetProperty("delta")[0].GetString().ShouldBe(Zebda.Domain.Catalog.StockAdjustmentRules.MaxStockMessage);
        (await factory.StockAsync(variantId)).ShouldBe(99_999_999);

        var exact = await admin.AdjustStockAsync(variantId, 1, "Restock");
        exact.StatusCode.ShouldBe(HttpStatusCode.OK, await exact.Content.ReadAsStringAsync(Ct));
        (await exact.JsonAsync()).GetProperty("stockQty").GetInt32().ShouldBe(100_000_000);
    }

    [Fact]
    public async Task TotalStock_IsSummedIn64Bits()
    {
        var admin = await factory.SuperAdminClientAsync();
        var categoryId = await admin.CreateCategoryIdAsync();
        var name = CatalogTestHelpers.Unique("مخزون كبير");
        var productId = await admin.CreateProductAsync(categoryId, name);
        for (var i = 0; i < 3; i++)
        {
            var variantId = await admin.CreateVariantAsync(productId, 1000, null, null, null, 0);
            await factory.ExecuteAsync($"UPDATE catalog.product_variants SET stock_qty = 2000000000 WHERE id = '{variantId}'");
        }

        var response = await admin.GetAsync($"/api/v1/admin/products?q={CatalogTestHelpers.Q(name)}", Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));

        (await response.JsonAsync()).GetProperty("items")[0].GetProperty("totalStock").GetInt64().ShouldBe(6_000_000_000L);
    }

    [Fact]
    public async Task Movements_ShowOrderReasons()
    {
        var admin = await factory.SuperAdminClientAsync();
        var variantId = await admin.NewVariantAsync();
        var buyer = await factory.NewBuyerAsync();
        var orderId = await buyer.CheckoutIdAsync(variantId, 2);
        (await admin.AdminCancelAsync(orderId)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await factory.DrainOutboxAsync();

        var response = await admin.GetAsync($"/api/v1/admin/variants/{variantId}/stock-movements", Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        var reasons = (await response.JsonAsync()).GetProperty("items").EnumerateArray().Select(m => m.GetProperty("reason").GetString()).ToList();

        reasons.ShouldContain("OrderPlaced");
        reasons.ShouldContain("OrderCancelled");
    }
}
