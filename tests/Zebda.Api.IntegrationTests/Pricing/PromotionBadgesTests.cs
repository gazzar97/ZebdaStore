using System.Net;
using System.Text.Json;
using Zebda.Api.IntegrationTests.Infrastructure;

namespace Zebda.Api.IntegrationTests.Pricing;

/// <summary>P3 AC 10: <c>promotionBadges</c> of cards and details come from the live Product/Category promotions.</summary>
[Collection(ApiCollection.Name)]
public class PromotionBadgesTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ProductAndAncestorCategoryPromotions_AreBadges_ByPriority_AtMostThree()
    {
        var admin = await factory.SuperAdminClientAsync();
        var grandparent = await admin.CreateCategoryIdAsync();
        var parent = await admin.CreateCategoryIdAsync(parentId: grandparent);
        var leaf = await admin.CreateCategoryIdAsync(parentId: parent);
        var sibling = await admin.CreateCategoryIdAsync(parentId: grandparent);
        var (productId, _) = await admin.PublishProductAsync(leaf);
        var (plainProduct, _) = await admin.PublishProductAsync(sibling);

        await admin.LivePromotionAsync(PricingTestHelpers.PromotionBody(name: "عرض المنتج", scope: "Product", targetIds: [productId], priority: 2));
        await admin.LivePromotionAsync(PricingTestHelpers.PromotionBody(name: "عرض القسم", scope: "Category", targetIds: [grandparent], priority: 1));
        var paused = await admin.LivePromotionAsync(PricingTestHelpers.PromotionBody(name: "موقوف", scope: "Product", targetIds: [productId]));
        await admin.LifecycleAsync("promotions", paused, "pause");
        await admin.LivePromotionAsync(PricingTestHelpers.PromotionBody(name: "لاحقاً", scope: "Product", targetIds: [productId], startsAt: DateTimeOffset.UtcNow.AddDays(3)));
        await admin.CreatePromotionAsync(PricingTestHelpers.PromotionBody(name: "مسودة", scope: "Product", targetIds: [productId]));
        await admin.LivePromotionAsync(PricingTestHelpers.PromotionBody(name: "عرض الشقيق", scope: "Category", targetIds: [sibling], priority: 0));

        (await DetailBadgesAsync(productId)).ShouldBe(["عرض القسم", "عرض المنتج"]);
        (await CardBadgesAsync(leaf, productId)).ShouldBe(["عرض القسم", "عرض المنتج"]);
        (await DetailBadgesAsync(plainProduct)).ShouldBe(["عرض الشقيق", "عرض القسم"]);

        await admin.LivePromotionAsync(PricingTestHelpers.PromotionBody(name: "ثالث", scope: "Category", targetIds: [parent], priority: 3));
        await admin.LivePromotionAsync(PricingTestHelpers.PromotionBody(name: "رابع", scope: "Category", targetIds: [leaf], priority: 4));
        (await DetailBadgesAsync(productId)).ShouldBe(["عرض القسم", "عرض المنتج", "ثالث"]);
    }

    [Fact]
    public async Task ProductWithoutPromotions_HasNoBadges()
    {
        var admin = await factory.SuperAdminClientAsync();
        var category = await admin.CreateCategoryIdAsync();
        var (productId, _) = await admin.PublishProductAsync(category);

        (await DetailBadgesAsync(productId)).ShouldBeEmpty();
        (await CardBadgesAsync(category, productId)).ShouldBeEmpty();
    }

    private async Task<List<string>> DetailBadgesAsync(Guid productId)
    {
        var response = await factory.Client().GetAsync($"/api/v1/products/{productId}", Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return Names((await response.JsonAsync()).GetProperty("promotionBadges"));
    }

    private async Task<List<string>> CardBadgesAsync(Guid categoryId, Guid productId)
    {
        var response = await factory.Client().GetAsync($"/api/v1/products?categoryId={categoryId}", Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var card = (await response.JsonAsync()).GetProperty("items").EnumerateArray().Single(i => i.GetProperty("id").GetGuid() == productId);
        return Names(card.GetProperty("promotionBadges"));
    }

    private static List<string> Names(JsonElement badges) => badges.EnumerateArray().Select(b => b.GetString()!).ToList();
}
