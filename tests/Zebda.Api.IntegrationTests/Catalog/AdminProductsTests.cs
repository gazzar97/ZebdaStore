using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Zebda.Api.IntegrationTests.Infrastructure;
using static Zebda.Api.IntegrationTests.Infrastructure.CatalogTestHelpers;

namespace Zebda.Api.IntegrationTests.Catalog;

/// <summary>AC 15: product CRUD, activation rule, list filters/aggregates and images.</summary>
[Collection(ApiCollection.Name)]
public class AdminProductsTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<Dictionary<Guid, JsonElement>> ListAsync(HttpClient admin, string query)
    {
        var response = await admin.GetAsync("/api/v1/admin/products?pageSize=100&" + query, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        return (await response.JsonAsync()).GetProperty("items").EnumerateArray().ToDictionary(i => i.GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task Create_IsInactive_AndNeedsAVariantToActivate()
    {
        var admin = await factory.SuperAdminClientAsync();
        var category = await admin.CreateCategoryIdAsync();

        var created = await admin.PostAsJsonAsync("/api/v1/admin/products", new { name = "  حليب   كامل الدسم ", categoryId = category, description = "لتر" }, Ct);
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        var body = await created.JsonAsync();
        var id = body.GetProperty("id").GetGuid();
        created.Headers.Location!.ToString().ShouldBe($"/api/v1/admin/products/{id}");
        created.Headers.ETag.ShouldNotBeNull();
        body.GetProperty("isActive").GetBoolean().ShouldBeFalse();
        body.GetProperty("name").GetString().ShouldBe("حليب كامل الدسم");
        body.GetProperty("variants").GetArrayLength().ShouldBe(0);

        await (await admin.PostAsync($"/api/v1/admin/products/{id}/activate", null, Ct)).ShouldBeProblemAsync(HttpStatusCode.Conflict, "catalog.product_not_activatable");
        await admin.CreateVariantAsync(id, stock: 3);
        await admin.ActivateProductAsync(id);
        await admin.ActivateProductAsync(id);
        (await factory.PublicProductIdsAsync($"categoryId={category}")).ShouldBe([id]);

        (await admin.PostAsync($"/api/v1/admin/products/{id}/deactivate", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await factory.PublicProductIdsAsync($"categoryId={category}")).ShouldBeEmpty();
        await (await admin.PostAsync($"/api/v1/admin/products/{Guid.NewGuid()}/activate", null, Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "common.not_found");
    }

    [Fact]
    public async Task Create_Validates()
    {
        var admin = await factory.SuperAdminClientAsync();

        var unknown = await (await admin.PostAsJsonAsync("/api/v1/admin/products", new { name = "منتج", categoryId = Guid.NewGuid() }, Ct))
            .ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");
        unknown.GetProperty("errors").TryGetProperty("categoryId", out _).ShouldBeTrue();
        var noName = await (await admin.PostAsJsonAsync("/api/v1/admin/products", new { name = "", categoryId = Guid.NewGuid() }, Ct))
            .ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");
        noName.GetProperty("errors").TryGetProperty("name", out _).ShouldBeTrue();
    }

    [Fact]
    public async Task Update_UsesIfMatch_AndCanMoveCategory()
    {
        var admin = await factory.SuperAdminClientAsync();
        var category = await admin.CreateCategoryIdAsync();
        var other = await admin.CreateCategoryIdAsync();
        var id = await admin.CreateProductAsync(category);
        var get = await admin.GetAsync($"/api/v1/admin/products/{id}", Ct);
        var etag = get.ETag();

        await (await admin.SendJsonAsync(HttpMethod.Put, $"/api/v1/admin/products/{id}", new { name = "اسم", categoryId = other }))
            .ShouldBeProblemAsync(HttpStatusCode.PreconditionRequired, "common.precondition_required");
        var updated = await admin.SendJsonAsync(HttpMethod.Put, $"/api/v1/admin/products/{id}", new { name = "اسم جديد", categoryId = other, description = "وصف" }, etag);
        updated.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await updated.JsonAsync();
        body.GetProperty("categoryId").GetGuid().ShouldBe(other);
        body.GetProperty("description").GetString().ShouldBe("وصف");
        await (await admin.SendJsonAsync(HttpMethod.Put, $"/api/v1/admin/products/{id}", new { name = "اسم", categoryId = other }, etag))
            .ShouldBeProblemAsync(HttpStatusCode.PreconditionFailed, "common.precondition_failed");
        var badCategory = await (await admin.SendJsonAsync(HttpMethod.Put, $"/api/v1/admin/products/{id}", new { name = "اسم", categoryId = Guid.NewGuid() }, updated.ETag()))
            .ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");
        badCategory.GetProperty("errors").TryGetProperty("categoryId", out _).ShouldBeTrue();
        await (await admin.GetAsync($"/api/v1/admin/products/{Guid.NewGuid()}", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "common.not_found");
    }

    [Fact]
    public async Task List_Filters_AndAggregates()
    {
        var admin = await factory.SuperAdminClientAsync();
        var root = await admin.CreateCategoryIdAsync();
        var child = await admin.CreateCategoryIdAsync(parentId: root);
        var token = Guid.NewGuid().ToString("N")[..6];
        var skuPrefix = "AG" + token.ToUpperInvariant();

        var (available, _) = await admin.PublishProductAsync(root, $"تفاح {token}", price: 3000, stock: 50);
        var multi = await admin.CreateProductAsync(child, $"موز {token}");
        await admin.CreateVariantAsync(multi, price: 2000, stock: 2, sku: skuPrefix + "-1");
        await admin.CreateVariantAsync(multi, price: 6000, salePrice: 5000, stock: 0, sku: skuPrefix + "-2");
        var low = multi;
        var inactive = await admin.CreateProductAsync(child, $"كمثرى {token}");
        await admin.CreateVariantAsync(inactive, price: 1000);
        var empty = await admin.CreateProductAsync(child, $"خوخ {token}");

        var all = await ListAsync(admin, $"categoryId={root}");
        all.Keys.ShouldBe([available, multi, inactive, empty], ignoreOrder: true);
        (await ListAsync(admin, $"categoryId={child}")).Keys.ShouldBe([multi, inactive, empty], ignoreOrder: true);
        (await ListAsync(admin, $"categoryId={root}&isActive=true")).Keys.ShouldBe([available]);
        (await ListAsync(admin, $"categoryId={root}&isActive=false")).Keys.ShouldBe([multi, inactive, empty], ignoreOrder: true);
        (await ListAsync(admin, $"categoryId={root}&onSale=true")).Keys.ShouldBe([multi]);
        (await ListAsync(admin, $"categoryId={root}&stock=LowStock")).Keys.ShouldBe([low]);
        (await ListAsync(admin, $"categoryId={root}&stock=OutOfStock")).Keys.ShouldBe([multi, inactive], ignoreOrder: true);
        (await ListAsync(admin, $"q={Q("موز " + token)}")).Keys.ShouldBe([multi]);
        (await ListAsync(admin, $"q={skuPrefix.ToLowerInvariant()}")).Keys.ShouldBe([multi]);

        var row = all[multi];
        row.GetProperty("variantCount").GetInt32().ShouldBe(2);
        row.GetProperty("minPrice").GetInt64().ShouldBe(2000);
        row.GetProperty("maxPrice").GetInt64().ShouldBe(6000);
        row.GetProperty("totalStock").GetInt32().ShouldBe(2);
        row.GetProperty("stockStatus").GetString().ShouldBe("LowStock");
        row.GetProperty("hasActiveSale").GetBoolean().ShouldBeTrue();
        row.GetProperty("categoryName").GetString().ShouldNotBeNullOrEmpty();
        var emptyRow = all[empty];
        emptyRow.GetProperty("variantCount").GetInt32().ShouldBe(0);
        emptyRow.GetProperty("minPrice").ValueKind.ShouldBe(JsonValueKind.Null);
        emptyRow.GetProperty("stockStatus").ValueKind.ShouldBe(JsonValueKind.Null);
        all[available].GetProperty("stockStatus").GetString().ShouldBe("Available");
        all[available].GetProperty("hasActiveSale").GetBoolean().ShouldBeFalse();

        (await ListAsync(admin, $"categoryId={root}&stock=lowstock")).Keys.ShouldBe([low]);
        foreach (var bad in new[] { "Plenty", "1", "Available" })
        {
            var problem = await (await admin.GetAsync("/api/v1/admin/products?stock=" + bad, Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");
            problem.GetProperty("errors").TryGetProperty("stock", out _).ShouldBeTrue(bad);
        }
    }

    [Fact]
    public async Task SetImages_ValidatesIds_AndKeepsOrder()
    {
        var admin = await factory.SuperAdminClientAsync();
        var category = await admin.CreateCategoryIdAsync();
        var id = await admin.CreateProductAsync(category);
        var ids = new List<Guid>();
        for (var i = 0; i < 3; i++)
        {
            ids.Add(await admin.UploadImageIdAsync());
        }

        foreach (var bad in new object[] { Enumerable.Range(0, 11).Select(_ => ids[0]).ToArray(), new[] { ids[0], ids[0] }, new[] { ids[0], Guid.NewGuid() } })
        {
            var problem = await (await admin.SendJsonAsync(HttpMethod.Put, $"/api/v1/admin/products/{id}/images", new { imageIds = bad }))
                .ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");
            problem.GetProperty("errors").TryGetProperty("imageIds", out _).ShouldBeTrue();
        }

        (await admin.SendJsonAsync(HttpMethod.Put, $"/api/v1/admin/products/{id}/images", new { imageIds = new[] { ids[2], ids[0], ids[1] } })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var product = await (await admin.GetAsync($"/api/v1/admin/products/{id}", Ct)).JsonAsync();
        product.GetProperty("images").EnumerateArray().Select(i => i.GetProperty("id").GetGuid()).ShouldBe([ids[2], ids[0], ids[1]]);
        var row = (await ListAsync(admin, $"categoryId={category}"))[id];
        row.GetProperty("thumbUrl").GetString().ShouldBe($"/api/v1/images/{ids[2]}/thumb");

        (await admin.SendJsonAsync(HttpMethod.Put, $"/api/v1/admin/products/{id}/images", new { imageIds = new[] { ids[1] } })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await (await admin.GetAsync($"/api/v1/admin/products/{id}", Ct)).JsonAsync()).GetProperty("images").EnumerateArray().Select(i => i.GetProperty("id").GetGuid()).ShouldBe([ids[1]]);
        await (await admin.SendJsonAsync(HttpMethod.Put, $"/api/v1/admin/products/{Guid.NewGuid()}/images", new { imageIds = Array.Empty<Guid>() }))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound, "common.not_found");
    }
}
