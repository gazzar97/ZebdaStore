using System.Net;
using Zebda.Api.IntegrationTests.Infrastructure;

namespace Zebda.Api.IntegrationTests.Ordering;

/// <summary>P4 AC 15: <c>GET /admin/promo-codes/{id}/redemptions</c>.</summary>
[Collection(ApiCollection.Name)]
public class PromoRedemptionsTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Redemptions_AreListedNewestFirst_WithOrderReferences_AndStatusFilter()
    {
        var admin = await factory.SuperAdminClientAsync();
        var variantId = await admin.NewVariantAsync();
        var created = await admin.CreatePromoCodeAsync(PricingTestHelpers.PromoCodeBody(value: 500));
        var codeId = created.GetProperty("id").GetGuid();
        var code = created.GetProperty("code").GetString()!;
        await admin.LifecycleAsync("promo-codes", codeId, "activate");
        var first = await factory.NewBuyerAsync("عميل أول");
        var second = await factory.NewBuyerAsync("عميل ثاني");
        var firstOrder = await first.CheckoutAsync(variantId, 2, code);
        var secondOrder = await second.CheckoutAsync(variantId, 2, code);
        (await admin.AdminCancelAsync(firstOrder.GetProperty("orderId").GetGuid())).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await factory.DrainOutboxAsync();

        var all = await (await admin.GetAsync($"/api/v1/admin/promo-codes/{codeId}/redemptions", Ct)).JsonAsync();
        all.GetProperty("totalCount").GetInt32().ShouldBe(2);
        var items = all.GetProperty("items").EnumerateArray().ToList();
        items.Select(i => i.GetProperty("orderId").GetGuid()).ShouldBe([secondOrder.GetProperty("orderId").GetGuid(), firstOrder.GetProperty("orderId").GetGuid()]);
        items[0].GetProperty("orderNumber").GetString().ShouldBe(secondOrder.GetProperty("orderNumber").GetString());
        items[0].GetProperty("customerName").GetString().ShouldBe("عميل ثاني");
        items[0].GetProperty("status").GetString().ShouldBe("Applied");
        items[0].GetProperty("amount").GetInt64().ShouldBeGreaterThan(0);
        items[1].GetProperty("status").GetString().ShouldBe("Reversed");

        var reversed = await (await admin.GetAsync($"/api/v1/admin/promo-codes/{codeId}/redemptions?status=reversed", Ct)).JsonAsync();
        reversed.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("customerName").GetString()).ShouldBe(["عميل أول"]);
        var paged = await (await admin.GetAsync($"/api/v1/admin/promo-codes/{codeId}/redemptions?page=2&pageSize=1", Ct)).JsonAsync();
        paged.GetProperty("items").GetArrayLength().ShouldBe(1);

        await (await admin.GetAsync($"/api/v1/admin/promo-codes/{Guid.CreateVersion7()}/redemptions", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "common.not_found");
        (await (await admin.GetAsync($"/api/v1/admin/promo-codes/{codeId}/redemptions?status=Used&page=0", Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed"))
            .GetProperty("errors").EnumerateObject().Select(p => p.Name).ShouldBe(["status", "page"], ignoreOrder: true);
    }
}
