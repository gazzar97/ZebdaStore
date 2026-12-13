using System.Net;
using System.Text.Json;
using Zebda.Api.IntegrationTests.Infrastructure;
using static Zebda.Api.IntegrationTests.Infrastructure.CatalogTestHelpers;

namespace Zebda.Api.IntegrationTests.Catalog;

/// <summary>AC 4–8, 10: visibility, categories, listing, card, stock status and product details.</summary>
[Collection(ApiCollection.Name)]
public class PublicCatalogTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<JsonElement[]> PublicCategoriesAsync() =>
        (await (await factory.Client().GetAsync("/api/v1/categories", Ct)).JsonAsync()).EnumerateArray().ToArray();

    private async Task<JsonElement> ListAsync(string query)
    {
        var response = await factory.Client().GetAsync("/api/v1/products?" + query, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        return await response.JsonAsync();
    }

    [Fact]
    public async Task InactiveGrandparent_HidesTheProductEverywhere()
    {
        var admin = await factory.SuperAdminClientAsync();
        var root = await admin.CreateCategoryIdAsync();
        var child = await admin.CreateCategoryIdAsync(parentId: root);
        var leaf = await admin.CreateCategoryIdAsync(parentId: child);
        var (productId, _) = await admin.PublishProductAsync(leaf);

        (await factory.PublicProductIdsAsync($"categoryId={root}")).ShouldContain(productId);
        (await PublicCategoriesAsync()).Select(c => c.GetProperty("id").GetGuid()).ShouldContain(leaf);

        (await admin.PostAsync($"/api/v1/admin/categories/{root}/deactivate", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await factory.PublicProductIdsAsync($"categoryId={leaf}")).ShouldBeEmpty();
        (await factory.PublicProductIdsAsync("pageSize=100&sort=Newest")).ShouldNotContain(productId);
        (await PublicCategoriesAsync()).Select(c => c.GetProperty("id").GetGuid()).ShouldNotContain(leaf);
        var home = await (await factory.Client().GetAsync("/api/v1/home", Ct)).JsonAsync();
        home.GetProperty("newest").EnumerateArray().Select(p => p.GetProperty("id").GetGuid()).ShouldNotContain(productId);
        await (await factory.Client().GetAsync($"/api/v1/products/{productId}", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "common.not_found");
    }

    [Fact]
    public async Task ProductsWithoutActiveVariant_AndInactiveVariants_AreHidden()
    {
        var admin = await factory.SuperAdminClientAsync();
        var category = await admin.CreateCategoryIdAsync();
        var (productId, variantId) = await admin.PublishProductAsync(category);
        var second = await admin.CreateVariantAsync(productId, price: 9000, stock: 3);

        (await admin.PostAsync($"/api/v1/admin/variants/{second}/deactivate", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var details = await (await factory.Client().GetAsync($"/api/v1/products/{productId}", Ct)).JsonAsync();
        details.GetProperty("variants").EnumerateArray().Select(v => v.GetProperty("id").GetGuid()).ShouldBe([variantId]);

        (await admin.PostAsync($"/api/v1/admin/variants/{variantId}/deactivate", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await factory.PublicProductIdsAsync($"categoryId={category}")).ShouldBeEmpty();
        (await factory.Client().GetAsync($"/api/v1/products/{productId}", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await PublicCategoriesAsync()).Select(c => c.GetProperty("id").GetGuid()).ShouldNotContain(category);
    }

    [Fact]
    public async Task OutOfStockProducts_StayListed_WithAvailability()
    {
        var admin = await factory.SuperAdminClientAsync();
        var category = await admin.CreateCategoryIdAsync();
        var (productId, _) = await admin.PublishProductAsync(category, stock: 0);
        var (lowId, _) = await admin.PublishProductAsync(category, stock: 5);
        var (availableId, _) = await admin.PublishProductAsync(category, stock: 6);

        var items = (await ListAsync($"categoryId={category}")).GetProperty("items").EnumerateArray().ToDictionary(i => i.GetProperty("id").GetGuid());

        items[productId].GetProperty("availability").GetString().ShouldBe("OutOfStock");
        items[lowId].GetProperty("availability").GetString().ShouldBe("LowStock");
        items[availableId].GetProperty("availability").GetString().ShouldBe("Available");
    }

    [Fact]
    public async Task Categories_AreInTreeOrder_WithDepthAndImage()
    {
        var admin = await factory.SuperAdminClientAsync();
        var image = await admin.UploadImageIdAsync();
        var root = (await admin.CreateCategoryAsync(imageId: image)).GetProperty("id").GetGuid();
        var second = await admin.CreateCategoryIdAsync(parentId: root);
        var first = await admin.CreateCategoryIdAsync(parentId: root);
        var grandchild = await admin.CreateCategoryIdAsync(parentId: first);
        var empty = await admin.CreateCategoryIdAsync(parentId: root);
        await admin.PublishProductAsync(second);
        await admin.PublishProductAsync(grandchild);
        (await admin.SendJsonAsync(HttpMethod.Put, "/api/v1/admin/categories/order", new { parentId = root, categoryIds = new[] { first, second, empty } }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var list = (await PublicCategoriesAsync()).ToList();
        var ids = list.Select(c => c.GetProperty("id").GetGuid()).ToList();

        ids.ShouldNotContain(empty);
        var mine = ids.Where(id => id == root || id == first || id == second || id == grandchild).ToList();
        mine.ShouldBe([root, first, grandchild, second]);
        var rootEntry = list.Single(c => c.GetProperty("id").GetGuid() == root);
        rootEntry.GetProperty("depth").GetInt32().ShouldBe(1);
        rootEntry.GetProperty("imageUrl").GetString().ShouldBe($"/api/v1/images/{image}/thumb");
        list.Single(c => c.GetProperty("id").GetGuid() == grandchild).GetProperty("depth").GetInt32().ShouldBe(3);
        list.Single(c => c.GetProperty("id").GetGuid() == first).GetProperty("imageUrl").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Fact]
    public async Task Listing_RootIncludesDescendants_UnknownCategoryIsEmpty()
    {
        var admin = await factory.SuperAdminClientAsync();
        var root = await admin.CreateCategoryIdAsync();
        var child = await admin.CreateCategoryIdAsync(parentId: root);
        var (inRoot, _) = await admin.PublishProductAsync(root);
        var (inChild, _) = await admin.PublishProductAsync(child);

        (await factory.PublicProductIdsAsync($"categoryId={root}")).ShouldBe([inRoot, inChild], ignoreOrder: true);
        (await factory.PublicProductIdsAsync($"categoryId={child}")).ShouldBe([inChild]);
        var unknown = await ListAsync($"categoryId={Guid.NewGuid()}");
        unknown.GetProperty("items").GetArrayLength().ShouldBe(0);
        unknown.GetProperty("totalCount").GetInt32().ShouldBe(0);
    }

    [Fact]
    public async Task OnSale_FollowsTheSaleWindow_AtTheBoundaries()
    {
        var admin = await factory.SuperAdminClientAsync();
        var category = await admin.CreateCategoryIdAsync();
        var start = DateTimeOffset.UtcNow.AddDays(2);
        var end = start.AddDays(1);
        var (scheduled, _) = await admin.PublishProductAsync(category, price: 5000, salePrice: 4000, saleStartsAt: start, saleEndsAt: end);
        var (always, _) = await admin.PublishProductAsync(category, price: 5000, salePrice: 4500);
        await admin.PublishProductAsync(category, price: 5000);

        (await factory.PublicProductIdsAsync($"categoryId={category}&onSale=true")).ShouldBe([always]);

        using (factory.Clock.Freeze(start))
        {
            (await factory.PublicProductIdsAsync($"categoryId={category}&onSale=true")).ShouldBe([scheduled, always], ignoreOrder: true);
            var card = (await ListAsync($"categoryId={category}&onSale=true")).GetProperty("items").EnumerateArray().Single(i => i.GetProperty("id").GetGuid() == scheduled);
            card.GetProperty("fromPrice").GetInt64().ShouldBe(5000);
            card.GetProperty("fromSalePrice").GetInt64().ShouldBe(4000);
        }

        using (factory.Clock.Freeze(end.AddTicks(-10)))
        {
            (await factory.PublicProductIdsAsync($"categoryId={category}&onSale=true")).ShouldContain(scheduled);
        }

        using (factory.Clock.Freeze(end))
        {
            (await factory.PublicProductIdsAsync($"categoryId={category}&onSale=true")).ShouldBe([always]);
            var details = await (await factory.Client().GetAsync($"/api/v1/products/{scheduled}", Ct)).JsonAsync();
            details.GetProperty("variants")[0].GetProperty("salePrice").ValueKind.ShouldBe(JsonValueKind.Null);
            details.GetProperty("variants")[0].GetProperty("saleEndsAt").ValueKind.ShouldBe(JsonValueKind.Null);
        }
    }

    [Fact]
    public async Task Sorting_ByEffectivePrice_AndValidation()
    {
        var admin = await factory.SuperAdminClientAsync();
        var category = await admin.CreateCategoryIdAsync();
        var (mid, _) = await admin.PublishProductAsync(category, price: 3000);
        var (cheapBySale, _) = await admin.PublishProductAsync(category, price: 9000, salePrice: 1000);
        var (expensive, _) = await admin.PublishProductAsync(category, price: 5000);

        (await factory.PublicProductIdsAsync($"categoryId={category}&sort=PriceAsc")).ShouldBe([cheapBySale, mid, expensive]);
        (await factory.PublicProductIdsAsync($"categoryId={category}&sort=priceasc")).ShouldBe([cheapBySale, mid, expensive]);
        (await factory.PublicProductIdsAsync($"categoryId={category}&sort=PriceDesc")).ShouldBe([expensive, mid, cheapBySale]);
        (await factory.PublicProductIdsAsync($"categoryId={category}")).ShouldBe([expensive, cheapBySale, mid]);

        var bad = await (await factory.Client().GetAsync("/api/v1/products?sort=cheap", Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");
        bad.GetProperty("errors").TryGetProperty("sort", out _).ShouldBeTrue();
        var size = await (await factory.Client().GetAsync("/api/v1/products?pageSize=101", Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");
        size.GetProperty("errors").TryGetProperty("pageSize", out _).ShouldBeTrue();
    }

    [Fact]
    public async Task Paging_IsStable_OnEqualKeys()
    {
        var admin = await factory.SuperAdminClientAsync();
        var category = await admin.CreateCategoryIdAsync();
        var created = new List<Guid>();
        for (var i = 0; i < 5; i++)
        {
            created.Add((await admin.PublishProductAsync(category, price: 2000)).ProductId);
        }

        var pages = new List<Guid>();
        for (var page = 1; page <= 3; page++)
        {
            var body = await ListAsync($"categoryId={category}&sort=PriceAsc&page={page}&pageSize=2");
            body.GetProperty("totalCount").GetInt32().ShouldBe(5);
            body.GetProperty("page").GetInt32().ShouldBe(page);
            pages.AddRange(body.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetGuid()));
        }

        pages.Count.ShouldBe(5);
        pages.ShouldBe(created, ignoreOrder: true);
    }

    [Fact]
    public async Task Card_UsesTheCardVariant_AndHidesStock()
    {
        var admin = await factory.SuperAdminClientAsync();
        var category = await admin.CreateCategoryIdAsync();
        var image1 = await admin.UploadImageIdAsync();
        var image2 = await admin.UploadImageIdAsync();
        var productId = await admin.CreateProductAsync(category, "جبنة رومي");
        await admin.CreateVariantAsync(productId, price: 1000, stock: 0);
        await admin.CreateVariantAsync(productId, price: 3000, salePrice: 2500, stock: 3);
        await admin.CreateVariantAsync(productId, price: 2600, stock: 20);
        var inactive = await admin.CreateVariantAsync(productId, price: 500, stock: 5);
        (await admin.PostAsync($"/api/v1/admin/variants/{inactive}/deactivate", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await admin.SendJsonAsync(HttpMethod.Put, $"/api/v1/admin/products/{productId}/images", new { imageIds = new[] { image2, image1 } })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await admin.ActivateProductAsync(productId);

        var raw = await (await factory.Client().GetAsync($"/api/v1/products?categoryId={category}", Ct)).Content.ReadAsStringAsync(Ct);
        var card = JsonDocument.Parse(raw).RootElement.GetProperty("items")[0];

        card.GetProperty("fromPrice").GetInt64().ShouldBe(3000);
        card.GetProperty("fromSalePrice").GetInt64().ShouldBe(2500);
        card.GetProperty("hasMultipleVariants").GetBoolean().ShouldBeTrue();
        card.GetProperty("availability").GetString().ShouldBe("Available");
        card.GetProperty("promotionBadges").GetArrayLength().ShouldBe(0);
        card.GetProperty("imageUrl").GetString().ShouldBe($"/api/v1/images/{image2}/medium");
        raw.ShouldNotContain("stockQty", Case.Insensitive);
        raw.ShouldNotContain("stock_qty", Case.Insensitive);
    }

    [Fact]
    public async Task AllOutOfStock_CardFallsBackToCheapestActive()
    {
        var admin = await factory.SuperAdminClientAsync();
        var category = await admin.CreateCategoryIdAsync();
        var productId = await admin.CreateProductAsync(category);
        await admin.CreateVariantAsync(productId, price: 3000);
        await admin.CreateVariantAsync(productId, price: 2000);
        await admin.ActivateProductAsync(productId);

        var card = (await ListAsync($"categoryId={category}")).GetProperty("items")[0];

        card.GetProperty("fromPrice").GetInt64().ShouldBe(2000);
        card.GetProperty("fromSalePrice").ValueKind.ShouldBe(JsonValueKind.Null);
        card.GetProperty("availability").GetString().ShouldBe("OutOfStock");
        card.GetProperty("imageUrl").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Fact]
    public async Task Details_ImagesInOrder_ActiveVariantsInOrder()
    {
        var admin = await factory.SuperAdminClientAsync();
        var category = await admin.CreateCategoryIdAsync();
        Guid[] images = [await admin.UploadImageIdAsync(), await admin.UploadImageIdAsync(), await admin.UploadImageIdAsync()];
        var productId = await admin.CreateProductAsync(category, "زبادي", "زبادي طبيعي");
        var first = await admin.CreateVariantAsync(productId, price: 700, stock: 50);
        var second = await admin.PostVariantAsync(productId, price: 2600, salePrice: 2300, saleEndsAt: DateTimeOffset.UtcNow.AddDays(3), maxPerOrder: 4);
        var secondId = (await second.JsonAsync()).GetProperty("id").GetGuid();
        (await admin.SendJsonAsync(HttpMethod.Put, $"/api/v1/admin/products/{productId}/images", new { imageIds = images })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await admin.ActivateProductAsync(productId);

        var response = await factory.Client().GetAsync($"/api/v1/products/{productId}", Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var details = await response.JsonAsync();

        details.GetProperty("name").GetString().ShouldBe("زبادي");
        details.GetProperty("description").GetString().ShouldBe("زبادي طبيعي");
        details.GetProperty("categoryId").GetGuid().ShouldBe(category);
        var imageList = details.GetProperty("images").EnumerateArray().ToList();
        imageList.Select(i => i.GetProperty("id").GetGuid()).ShouldBe(images);
        imageList[0].GetProperty("thumbUrl").GetString().ShouldBe($"/api/v1/images/{images[0]}/thumb");
        imageList[0].GetProperty("largeUrl").GetString().ShouldBe($"/api/v1/images/{images[0]}/large");
        var variants = details.GetProperty("variants").EnumerateArray().ToList();
        variants.Select(v => v.GetProperty("id").GetGuid()).ShouldBe([first, secondId]);
        variants[1].GetProperty("salePrice").GetInt64().ShouldBe(2300);
        variants[1].GetProperty("saleEndsAt").ValueKind.ShouldBe(JsonValueKind.String);
        variants[1].GetProperty("maxPerOrder").GetInt32().ShouldBe(4);
        variants[1].GetProperty("availability").GetString().ShouldBe("OutOfStock");
        variants[0].GetProperty("salePrice").ValueKind.ShouldBe(JsonValueKind.Null);

        await (await factory.Client().GetAsync($"/api/v1/products/{Guid.NewGuid()}", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "common.not_found");
    }

    [Fact]
    public async Task PublicEndpoints_AnswerWithAnyOrNoToken()
    {
        var customer = await factory.SignInCustomerAsync();
        var admin = await factory.SignInSuperAdminAsync();

        foreach (var client in new[] { factory.Client(), factory.Client(customer.AccessToken), factory.Client(admin.AccessToken) })
        {
            foreach (var url in new[] { "/api/v1/categories", "/api/v1/home", "/api/v1/products" })
            {
                (await client.GetAsync(url, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK, url);
            }
        }
    }
}
