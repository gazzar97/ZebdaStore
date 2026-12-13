using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Zebda.Api.IntegrationTests.Infrastructure;
using static Zebda.Api.IntegrationTests.Infrastructure.CatalogTestHelpers;

namespace Zebda.Api.IntegrationTests.Catalog;

/// <summary>AC 14: category CRUD, tree rules, concurrency and reorder.</summary>
[Collection(ApiCollection.Name)]
public class AdminCategoriesTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static Task<HttpResponseMessage> PutAsync(HttpClient admin, Guid id, object body, string? ifMatch) =>
        admin.SendJsonAsync(HttpMethod.Put, $"/api/v1/admin/categories/{id}", body, ifMatch);

    private static async Task<string> ETagAsync(HttpClient admin, Guid id)
    {
        var response = await admin.GetAsync($"/api/v1/admin/categories/{id}", Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return response.ETag();
    }

    private static async Task<JsonElement[]> AdminListAsync(HttpClient admin) =>
        (await (await admin.GetAsync("/api/v1/admin/categories", Ct)).JsonAsync()).EnumerateArray().ToArray();

    [Fact]
    public async Task Create_ThreeLevels_ThenAFourthIsRejected()
    {
        var admin = await factory.SuperAdminClientAsync();

        var response = await admin.PostAsJsonAsync("/api/v1/admin/categories", new { name = Unique("ألبان"), slug = "dairy-" + Guid.NewGuid().ToString("N")[..6] }, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var root = (await response.JsonAsync()).GetProperty("id").GetGuid();
        response.Headers.Location!.ToString().ShouldBe($"/api/v1/admin/categories/{root}");
        response.Headers.ETag.ShouldNotBeNull();
        var child = await admin.CreateCategoryAsync(parentId: root);
        child.GetProperty("depth").GetInt32().ShouldBe(2);
        var grandchild = await admin.CreateCategoryAsync(parentId: child.GetProperty("id").GetGuid());
        grandchild.GetProperty("depth").GetInt32().ShouldBe(3);
        grandchild.GetProperty("isActive").GetBoolean().ShouldBeTrue();

        await (await admin.PostAsJsonAsync("/api/v1/admin/categories", new { name = Unique("رابع"), parentId = grandchild.GetProperty("id").GetGuid() }, Ct))
            .ShouldBeProblemAsync(HttpStatusCode.Conflict, "catalog.category_invalid_parent");
    }

    [Fact]
    public async Task Moves_ThatBreakTheTree_AreRejected()
    {
        var admin = await factory.SuperAdminClientAsync();
        var root = await admin.CreateCategoryIdAsync();
        var child = await admin.CreateCategoryIdAsync(parentId: root);
        var otherRoot = await admin.CreateCategoryIdAsync();
        var otherChild = await admin.CreateCategoryIdAsync(parentId: otherRoot);
        var rootName = (await (await admin.GetAsync($"/api/v1/admin/categories/{root}", Ct)).JsonAsync()).GetProperty("name").GetString();

        await (await PutAsync(admin, root, new { name = rootName, parentId = child }, await ETagAsync(admin, root)))
            .ShouldBeProblemAsync(HttpStatusCode.Conflict, "catalog.category_invalid_parent");
        await (await PutAsync(admin, root, new { name = rootName, parentId = otherChild }, await ETagAsync(admin, root)))
            .ShouldBeProblemAsync(HttpStatusCode.Conflict, "catalog.category_invalid_parent");
        await (await PutAsync(admin, root, new { name = rootName, parentId = root }, await ETagAsync(admin, root)))
            .ShouldBeProblemAsync(HttpStatusCode.Conflict, "catalog.category_invalid_parent");

        var moved = await PutAsync(admin, root, new { name = rootName, parentId = otherRoot }, await ETagAsync(admin, root));
        moved.StatusCode.ShouldBe(HttpStatusCode.OK, await moved.Content.ReadAsStringAsync(Ct));
        (await moved.JsonAsync()).GetProperty("depth").GetInt32().ShouldBe(2);
    }

    [Fact]
    public async Task Names_AreUniqueAmongSiblings_SlugsGlobally()
    {
        var admin = await factory.SuperAdminClientAsync();
        var parent = await admin.CreateCategoryIdAsync();
        var otherParent = await admin.CreateCategoryIdAsync();
        var name = Unique("Fresh");
        await admin.CreateCategoryAsync(name, parent, slug: "s-" + Guid.NewGuid().ToString("N")[..8]);

        await (await admin.PostAsJsonAsync("/api/v1/admin/categories", new { name = "  " + name.ToUpperInvariant() + " ", parentId = parent }, Ct))
            .ShouldBeProblemAsync(HttpStatusCode.Conflict, "catalog.category_name_taken");
        await admin.CreateCategoryAsync(name, otherParent);

        var slug = "slug-" + Guid.NewGuid().ToString("N")[..8];
        await admin.CreateCategoryAsync(slug: slug);
        await (await admin.PostAsJsonAsync("/api/v1/admin/categories", new { name = Unique("قسم"), slug }, Ct))
            .ShouldBeProblemAsync(HttpStatusCode.Conflict, "catalog.slug_taken");
        var invalid = await (await admin.PostAsJsonAsync("/api/v1/admin/categories", new { name = Unique("قسم"), slug = "Dairy Eggs" }, Ct))
            .ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");
        invalid.GetProperty("errors").TryGetProperty("slug", out _).ShouldBeTrue();
        var noName = await (await admin.PostAsJsonAsync("/api/v1/admin/categories", new { name = " " }, Ct))
            .ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");
        noName.GetProperty("errors").TryGetProperty("name", out _).ShouldBeTrue();
        var unknownParent = await (await admin.PostAsJsonAsync("/api/v1/admin/categories", new { name = Unique("قسم"), parentId = Guid.NewGuid() }, Ct))
            .ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");
        unknownParent.GetProperty("errors").TryGetProperty("parentId", out _).ShouldBeTrue();
    }

    [Fact]
    public async Task Update_UsesIfMatch()
    {
        var admin = await factory.SuperAdminClientAsync();
        var id = await admin.CreateCategoryIdAsync();
        var etag = await ETagAsync(admin, id);
        var newName = Unique("مخبوزات");

        await (await PutAsync(admin, id, new { name = newName }, null)).ShouldBeProblemAsync(HttpStatusCode.PreconditionRequired, "common.precondition_required");
        var updated = await PutAsync(admin, id, new { name = newName, slug = "bakery-" + Guid.NewGuid().ToString("N")[..6] }, etag);
        updated.StatusCode.ShouldBe(HttpStatusCode.OK);
        updated.ETag().ShouldNotBe(etag);
        (await updated.JsonAsync()).GetProperty("name").GetString().ShouldBe(newName);
        await (await PutAsync(admin, id, new { name = newName }, etag)).ShouldBeProblemAsync(HttpStatusCode.PreconditionFailed, "common.precondition_failed");

        var cleared = await PutAsync(admin, id, new { name = newName, slug = "" }, updated.ETag());
        cleared.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await cleared.JsonAsync()).GetProperty("slug").ValueKind.ShouldBe(JsonValueKind.Null);
        await (await PutAsync(admin, Guid.NewGuid(), new { name = newName }, etag)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "common.not_found");
        await (await admin.GetAsync($"/api/v1/admin/categories/{Guid.NewGuid()}", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "common.not_found");
    }

    [Fact]
    public async Task Reorder_RequiresExactlyTheChildren()
    {
        var admin = await factory.SuperAdminClientAsync();
        var parent = await admin.CreateCategoryIdAsync();
        var a = await admin.CreateCategoryIdAsync(parentId: parent);
        var b = await admin.CreateCategoryIdAsync(parentId: parent);
        var c = await admin.CreateCategoryIdAsync(parentId: parent);
        var foreign = await admin.CreateCategoryIdAsync();

        (await admin.SendJsonAsync(HttpMethod.Put, "/api/v1/admin/categories/order", new { parentId = parent, categoryIds = new[] { c, a, b } }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var adminOrder = (await AdminListAsync(admin)).Where(x => x.GetProperty("parentId").ValueKind != JsonValueKind.Null && x.GetProperty("parentId").GetGuid() == parent)
            .Select(x => x.GetProperty("id").GetGuid()).ToList();
        adminOrder.ShouldBe([c, a, b]);

        foreach (var ids in new[] { new[] { c, a }, new[] { c, a, b, foreign }, new[] { c, a, foreign }, new[] { c, a, a } })
        {
            var problem = await (await admin.SendJsonAsync(HttpMethod.Put, "/api/v1/admin/categories/order", new { parentId = parent, categoryIds = ids }))
                .ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");
            problem.GetProperty("errors").TryGetProperty("categoryIds", out _).ShouldBeTrue();
        }

        await admin.PublishProductAsync(a);
        await admin.PublishProductAsync(b);
        await admin.PublishProductAsync(c);
        var publicIds = (await (await factory.Client().GetAsync("/api/v1/categories", Ct)).JsonAsync()).EnumerateArray()
            .Select(x => x.GetProperty("id").GetGuid()).Where(id => id == a || id == b || id == c).ToList();
        publicIds.ShouldBe([c, a, b]);
    }

    [Fact]
    public async Task ActivateDeactivate_AreIdempotent_AndProductCountIsDirect()
    {
        var admin = await factory.SuperAdminClientAsync();
        var id = await admin.CreateCategoryIdAsync();
        await admin.CreateProductAsync(id);
        await admin.CreateProductAsync(id);

        for (var i = 0; i < 2; i++)
        {
            (await admin.PostAsync($"/api/v1/admin/categories/{id}/deactivate", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        var entry = (await AdminListAsync(admin)).Single(x => x.GetProperty("id").GetGuid() == id);
        entry.GetProperty("isActive").GetBoolean().ShouldBeFalse();
        entry.GetProperty("productCount").GetInt32().ShouldBe(2);

        for (var i = 0; i < 2; i++)
        {
            (await admin.PostAsync($"/api/v1/admin/categories/{id}/activate", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        (await (await admin.GetAsync($"/api/v1/admin/categories/{id}", Ct)).JsonAsync()).GetProperty("isActive").GetBoolean().ShouldBeTrue();
        await (await admin.PostAsync($"/api/v1/admin/categories/{Guid.NewGuid()}/activate", null, Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "common.not_found");
    }

    [Fact]
    public async Task ConcurrentCrossMoves_NeverCreateACycle()
    {
        var admin = await factory.SuperAdminClientAsync();
        var a = await admin.CreateCategoryAsync();
        var b = await admin.CreateCategoryAsync();
        var aId = a.GetProperty("id").GetGuid();
        var bId = b.GetProperty("id").GetGuid();
        var aTag = await ETagAsync(admin, aId);
        var bTag = await ETagAsync(admin, bId);

        var results = await Task.WhenAll(
            PutAsync(admin, aId, new { name = a.GetProperty("name").GetString(), parentId = bId }, aTag),
            PutAsync(admin, bId, new { name = b.GetProperty("name").GetString(), parentId = aId }, bTag));

        results.Count(r => r.StatusCode == HttpStatusCode.OK).ShouldBe(1);
        await results.Single(r => r.StatusCode != HttpStatusCode.OK).ShouldBeProblemAsync(HttpStatusCode.Conflict, "catalog.category_invalid_parent");
        var parents = (await AdminListAsync(admin)).Where(x => x.GetProperty("id").GetGuid() == aId || x.GetProperty("id").GetGuid() == bId)
            .Count(x => x.GetProperty("parentId").ValueKind == JsonValueKind.Null);
        parents.ShouldBe(1);
    }
}
