using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Zebda.Api.IntegrationTests.Infrastructure;

namespace Zebda.Api.IntegrationTests.Pricing;

/// <summary>P3 AC 11: admin promotions — create, validation, targets, lifecycle, If-Match, list, audit.</summary>
[Collection(ApiCollection.Name)]
public class AdminPromotionsTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Create_IsADraft_WithLocationETagAndTargetNames()
    {
        var admin = await factory.SuperAdminClientAsync();
        var categoryName = CatalogTestHelpers.Unique("ألبان");
        var category = await admin.CreateCategoryIdAsync(categoryName);

        var response = await admin.PostAsJsonAsync(
            "/api/v1/admin/promotions",
            PricingTestHelpers.PromotionBody(name: "  خصم   الألبان ", scope: "Category", targetIds: [category], maxDiscount: 5000),
            Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var body = await response.JsonAsync();
        var id = body.GetProperty("id").GetGuid();
        response.Headers.Location!.ToString().ShouldBe($"/api/v1/admin/promotions/{id}");
        response.Headers.ETag.ShouldNotBeNull();
        body.GetProperty("name").GetString().ShouldBe("خصم الألبان");
        body.GetProperty("status").GetString().ShouldBe("Draft");
        body.GetProperty("isLive").GetBoolean().ShouldBeFalse();
        var target = body.GetProperty("targets").EnumerateArray().Single();
        target.GetProperty("id").GetGuid().ShouldBe(category);
        target.GetProperty("name").GetString().ShouldBe(categoryName);

        var audit = await factory.QueryAsync($"SELECT action FROM platform.audit_logs WHERE entity_id = '{id}'", r => r.GetString(0));
        audit.ShouldBe(["promotion.create"]);
    }

    public static TheoryData<string, string> InvalidBodies => new()
    {
        { """{"name":"x","scope":"Cart","targetIds":[],"discountType":"Percent","value":1000,"startsAt":"2026-01-01T00:00:00Z","priority":1,"isStackable":true}""", "name" },
        { $$"""{"name":"عرض","scope":"Cart","targetIds":["{{Guid.NewGuid()}}"],"discountType":"Percent","value":1000,"startsAt":"2026-01-01T00:00:00Z","priority":1,"isStackable":true}""", "targetIds" },
        { """{"name":"عرض","scope":"Product","targetIds":[],"discountType":"Percent","value":1000,"startsAt":"2026-01-01T00:00:00Z","priority":1,"isStackable":true}""", "targetIds" },
        { $$"""{"name":"عرض","scope":"Product","targetIds":["{{Guid.NewGuid()}}"],"discountType":"Percent","value":1000,"startsAt":"2026-01-01T00:00:00Z","priority":1,"isStackable":true}""", "targetIds" },
        { """{"name":"عرض","scope":"Cart","targetIds":[],"discountType":"Percent","value":10001,"startsAt":"2026-01-01T00:00:00Z","priority":1,"isStackable":true}""", "value" },
        { """{"name":"عرض","scope":"Cart","targetIds":[],"discountType":"Fixed","value":100000001,"startsAt":"2026-01-01T00:00:00Z","priority":1,"isStackable":true}""", "value" },
        { """{"name":"عرض","scope":"Cart","targetIds":[],"discountType":"Fixed","value":1000,"maxDiscount":500,"startsAt":"2026-01-01T00:00:00Z","priority":1,"isStackable":true}""", "maxDiscount" },
        { """{"name":"عرض","scope":"Cart","targetIds":[],"discountType":"Percent","value":1000,"minSubtotal":0,"startsAt":"2026-01-01T00:00:00Z","priority":1,"isStackable":true}""", "minSubtotal" },
        { """{"name":"عرض","scope":"Cart","targetIds":[],"discountType":"Percent","value":1000,"startsAt":"2026-01-01T00:00:00Z","endsAt":"2026-01-01T00:00:00Z","priority":1,"isStackable":true}""", "endsAt" },
        { """{"name":"عرض","scope":"Cart","targetIds":[],"discountType":"Percent","value":1000,"startsAt":"2026-01-01T00:00:00Z","priority":1001,"isStackable":true}""", "priority" },
        { """{"name":"عرض","scope":"Cart","targetIds":[],"discountType":"Percent","value":1000,"priority":1,"isStackable":true}""", "startsAt" },
    };

    [Theory]
    [MemberData(nameof(InvalidBodies))]
    public async Task InvalidRequest_Returns400WithTheField(string json, string field)
    {
        var admin = await factory.SuperAdminClientAsync();
        using var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");

        var response = await admin.PostAsync("/api/v1/admin/promotions", content, Ct);

        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");
        problem.GetProperty("errors").TryGetProperty(field, out _).ShouldBeTrue(problem.GetRawText());
    }

    [Fact]
    public async Task MoreThanAHundredTargets_Returns400()
    {
        var admin = await factory.SuperAdminClientAsync();

        var response = await admin.PostAsJsonAsync(
            "/api/v1/admin/promotions",
            PricingTestHelpers.PromotionBody(scope: "Product", targetIds: Enumerable.Range(0, 101).Select(_ => Guid.NewGuid()).ToArray()),
            Ct);

        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");
        problem.GetProperty("errors").TryGetProperty("targetIds", out _).ShouldBeTrue();
    }

    [Fact]
    public async Task Lifecycle_FollowsTheDocumentedTransitions()
    {
        var admin = await factory.SuperAdminClientAsync();
        var category = await admin.CreateCategoryIdAsync();
        var id = (await admin.CreatePromotionAsync(PricingTestHelpers.PromotionBody(scope: "Category", targetIds: [category]))).GetProperty("id").GetGuid();

        await (await admin.PostAsync($"/api/v1/admin/promotions/{id}/pause", null, Ct)).ShouldBeProblemAsync(HttpStatusCode.Conflict, "pricing.status_transition_invalid");
        await admin.LifecycleAsync("promotions", id, "activate");
        await admin.LifecycleAsync("promotions", id, "activate");
        (await GetAsync(admin, id)).GetProperty("isLive").GetBoolean().ShouldBeTrue();
        await admin.LifecycleAsync("promotions", id, "pause");
        (await GetAsync(admin, id)).GetProperty("status").GetString().ShouldBe("Paused");
        await admin.LifecycleAsync("promotions", id, "end");
        await admin.LifecycleAsync("promotions", id, "end");

        var ended = await GetAsync(admin, id);
        ended.GetProperty("status").GetString().ShouldBe("Ended");
        ended.GetProperty("isLive").GetBoolean().ShouldBeFalse();
        await (await admin.PostAsync($"/api/v1/admin/promotions/{id}/activate", null, Ct)).ShouldBeProblemAsync(HttpStatusCode.Conflict, "pricing.status_transition_invalid");
        await (await admin.PostAsync($"/api/v1/admin/promotions/{id}/pause", null, Ct)).ShouldBeProblemAsync(HttpStatusCode.Conflict, "pricing.status_transition_invalid");

        var etag = (await admin.GetAsync($"/api/v1/admin/promotions/{id}", Ct)).ETag();
        var put = await admin.SendJsonAsync(HttpMethod.Put, $"/api/v1/admin/promotions/{id}", PricingTestHelpers.PromotionBody(scope: "Category", targetIds: [category]), etag);
        await put.ShouldBeProblemAsync(HttpStatusCode.Conflict, "pricing.not_editable");
    }

    [Fact]
    public async Task Update_NeedsIfMatch_AndRejectsAStaleVersion()
    {
        var admin = await factory.SuperAdminClientAsync();
        var category = await admin.CreateCategoryIdAsync();
        var created = await admin.PostAsJsonAsync("/api/v1/admin/promotions", PricingTestHelpers.PromotionBody(scope: "Category", targetIds: [category]), Ct);
        var id = (await created.JsonAsync()).GetProperty("id").GetGuid();
        var etag = created.ETag();
        var body = PricingTestHelpers.PromotionBody(name: "عرض معدّل", scope: "Category", targetIds: [category], value: 1500);

        await (await admin.SendJsonAsync(HttpMethod.Put, $"/api/v1/admin/promotions/{id}", body)).ShouldBeProblemAsync(HttpStatusCode.PreconditionRequired, "common.precondition_required");

        var updated = await admin.SendJsonAsync(HttpMethod.Put, $"/api/v1/admin/promotions/{id}", body, etag);
        updated.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await updated.JsonAsync()).Long("value").ShouldBe(1500);
        updated.ETag().ShouldNotBe(etag);

        await (await admin.SendJsonAsync(HttpMethod.Put, $"/api/v1/admin/promotions/{id}", body, etag)).ShouldBeProblemAsync(HttpStatusCode.PreconditionFailed, "common.precondition_failed");
        var audit = await factory.QueryAsync($"SELECT action FROM platform.audit_logs WHERE entity_id = '{id}' ORDER BY created_at", r => r.GetString(0));
        audit.ShouldBe(["promotion.create", "promotion.update"]);
    }

    [Fact]
    public async Task List_FiltersByNameAndStatus_WithPaging()
    {
        var admin = await factory.SuperAdminClientAsync();
        var tag = Guid.NewGuid().ToString("N")[..8];
        var category = await admin.CreateCategoryIdAsync();
        for (var i = 0; i < 3; i++)
        {
            await admin.CreatePromotionAsync(PricingTestHelpers.PromotionBody(name: $"عرض {tag} {i}", scope: "Category", targetIds: [category]));
        }

        var active = (await admin.CreatePromotionAsync(PricingTestHelpers.PromotionBody(name: $"نشط {tag.ToUpperInvariant()}", scope: "Category", targetIds: [category]))).GetProperty("id").GetGuid();
        await admin.LifecycleAsync("promotions", active, "activate");

        var page = await (await admin.GetAsync($"/api/v1/admin/promotions?q={tag}&pageSize=2&page=1", Ct)).JsonAsync();
        page.GetProperty("totalCount").GetInt32().ShouldBe(4);
        page.GetProperty("items").GetArrayLength().ShouldBe(2);
        page.GetProperty("items")[0].GetProperty("id").GetGuid().ShouldBe(active);

        var activeOnly = await (await admin.GetAsync($"/api/v1/admin/promotions?q={tag}&status=active", Ct)).JsonAsync();
        activeOnly.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetGuid()).ShouldBe([active]);

        var invalid = await admin.GetAsync("/api/v1/admin/promotions?status=Live", Ct);
        var problem = await invalid.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");
        problem.GetProperty("errors").TryGetProperty("status", out _).ShouldBeTrue();
    }

    private static async Task<JsonElement> GetAsync(HttpClient admin, Guid id)
    {
        var response = await admin.GetAsync($"/api/v1/admin/promotions/{id}", Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await response.JsonAsync();
    }
}
