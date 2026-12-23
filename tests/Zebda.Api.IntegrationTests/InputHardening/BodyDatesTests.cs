using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Zebda.Api.IntegrationTests.Gamification;
using Zebda.Api.IntegrationTests.Infrastructure;

namespace Zebda.Api.IntegrationTests.InputHardening;

/// <summary>P5 B1b, AC 1 to 4: dates in request bodies (06 §1).</summary>
[Collection(ApiCollection.Name)]
public class BodyDatesTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>A request that is accepted as it is, and the table it writes to.</summary>
    private sealed record Target(HttpClient Admin, HttpMethod Method, string Url, string? ETag, JsonObject Body, string Table);

    public static MatrixTheoryData<string, string, string> OffsetCases => new(["promotions", "promo-codes"], ["POST", "PUT"], ["startsAt", "endsAt", "both"]);

    /// <summary>AC 1: the same moment, in UTC, in the row and the answer.</summary>
    [Theory]
    [MemberData(nameof(OffsetCases))]
    public async Task ADateWithAnOffset_IsStoredAsUtc(string resource, string method, string fields)
    {
        var target = await TargetAsync($"{method} {resource}");
        target.Body["startsAt"] = fields == "endsAt" ? "2027-03-01T08:00:00Z" : "2027-03-01T10:00:00+02:00";
        target.Body["endsAt"] = fields == "startsAt" ? "2027-03-31T22:00:00Z" : "2027-04-01T00:00:00+02:00";

        var response = await SendAsync(target);

        response.StatusCode.ShouldBe(method == "POST" ? HttpStatusCode.Created : HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        var body = await response.JsonAsync();
        Dates(body).ShouldBe(("2027-03-01T08:00:00Z", "2027-03-31T22:00:00Z"));
        (await StoredDatesAsync(target.Table, body.GetProperty("id").GetGuid())).ShouldBe(("2027-03-01T08:00:00.000000", "2027-03-31T22:00:00.000000"));
    }

    /// <summary>AC 2: the row, the answer and the audit row have the same six decimals.</summary>
    [Theory]
    [InlineData("POST promotions")]
    [InlineData("PUT promotions")]
    [InlineData("POST promo-codes")]
    [InlineData("PUT promo-codes")]
    public async Task SevenDecimals_AreCutToSix_AndTheEndMustStillBeLater(string call)
    {
        var target = await TargetAsync(call);
        target.Body["startsAt"] = "2027-03-01T08:00:00.1234561Z";
        target.Body["endsAt"] = "2027-03-01T08:00:00.1234562Z";
        var problem = await (await SendAsync(target)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");
        problem.GetProperty("errors").EnumerateObject().Select(e => e.Name).ShouldBe(["endsAt"]);

        target.Body["startsAt"] = "2027-03-01T08:00:00.1234567Z";
        target.Body["endsAt"] = "2027-03-31T22:00:00.7654329Z";
        var response = await SendAsync(target);
        response.IsSuccessStatusCode.ShouldBeTrue(await response.Content.ReadAsStringAsync(Ct));

        var body = await response.JsonAsync();
        var id = body.GetProperty("id").GetGuid();
        Dates(body).ShouldBe(("2027-03-01T08:00:00.123456Z", "2027-03-31T22:00:00.765432Z"));
        (await StoredDatesAsync(target.Table, id)).ShouldBe(("2027-03-01T08:00:00.123456", "2027-03-31T22:00:00.765432"));
        var audited = await factory.QueryAsync($"SELECT after::text FROM platform.audit_logs WHERE entity_id = '{id}' ORDER BY created_at DESC, id DESC LIMIT 1", r => r.GetString(0));
        var after = JsonDocument.Parse(audited.Single()).RootElement;
        new[] { "startsAt", "endsAt" }.Select(name => after.GetProperty(name).GetDateTimeOffset())
            .ShouldBe([new DateTimeOffset(2027, 3, 1, 8, 0, 0, TimeSpan.Zero).AddTicks(1_234_560), new DateTimeOffset(2027, 3, 31, 22, 0, 0, TimeSpan.Zero).AddTicks(7_654_320)]);
    }

    /// <summary>AC 3: nothing compares the dates of an <c>Active</c> row in a way that a round trip breaks.</summary>
    [Theory]
    [InlineData("promotions")]
    [InlineData("promo-codes")]
    public async Task AGetAnswerSentBack_KeepsTheDatesWhileActive(string resource)
    {
        var post = await TargetAsync($"POST {resource}");
        post.Body["startsAt"] = "2026-03-01T10:00:00.1234567+02:00";
        post.Body["endsAt"] = "2027-04-01T00:00:00.7654321+02:00";
        var id = (await (await SendAsync(post)).JsonAsync()).GetProperty("id").GetGuid();
        await post.Admin.LifecycleAsync(resource, id, "activate");
        var stored = await StoredDatesAsync(post.Table, id);

        var get = await post.Admin.GetAsync($"{post.Url}/{id}", Ct);
        var saved = await get.JsonAsync();
        saved.GetProperty("status").GetString().ShouldBe("Active");
        var body = new JsonObject();
        foreach (var name in post.Body.Select(p => p.Key))
        {
            body[name] = name == "targetIds" ? new JsonArray() : JsonNode.Parse(saved.GetProperty(name).GetRawText());
        }

        var put = await post.Admin.SendRawAsync(HttpMethod.Put, $"{post.Url}/{id}", body.ToJsonString(), get.ETag());

        put.StatusCode.ShouldBe(HttpStatusCode.OK, await put.Content.ReadAsStringAsync(Ct));
        Dates(await put.JsonAsync()).ShouldBe(Dates(saved));
        (await StoredDatesAsync(post.Table, id)).ShouldBe(stored);
        stored.ShouldBe(("2026-03-01T08:00:00.123456", "2027-03-31T22:00:00.765432"));
        await post.Admin.LifecycleAsync(resource, id, "end"); // a live Cart promotion would change the prices of other tests
    }

    public static TheoryData<string> Calls =>
    [
        "POST promotions", "PUT promotions", "POST promo-codes", "PUT promo-codes", "POST campaigns", "PUT campaigns", "POST campaigns/validate",
        "POST variants", "PUT variants/price",
    ];

    /// <summary>AC 4: without an offset the moment would depend on the time zone of the server.</summary>
    [Theory]
    [MemberData(nameof(Calls))]
    public async Task ADateWithoutAnOffset_Is400_AndWritesNothing(string call)
    {
        var target = await TargetAsync(call);
        var before = await SnapshotAsync(target.Table);
        foreach (var field in DateFields(target))
        {
            foreach (var text in new[] { "2027-06-01T00:00:00", "2027-06-01T00:00:00.123", "2027-06-01T00:00", "2027-06-01", "2027-06-01T00:00:00 +02:00", "tomorrow", "" })
            {
                var body = target.Body.DeepClone().AsObject();
                body[field] = text;
                var problem = await (await SendAsync(target with { Body = body })).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");
                problem.TryGetProperty("errors", out _).ShouldBeFalse($"{field} {text}");
            }
        }

        (await SnapshotAsync(target.Table)).ShouldBe(before);
    }

    [Theory]
    [MemberData(nameof(Calls))]
    public async Task ADateWithAnOffset_IsAccepted(string call)
    {
        foreach (var offset in new[] { "Z", "+02:00", "-05:30" })
        {
            var target = await TargetAsync(call);
            var fields = DateFields(target);
            target.Body[fields[0]] = "2027-06-01T00:00:00" + offset;
            target.Body[fields[1]] = "2027-07-01T00:00:00" + offset;

            var response = await SendAsync(target);

            response.IsSuccessStatusCode.ShouldBeTrue(offset + await response.Content.ReadAsStringAsync(Ct));
            if (call == "POST campaigns/validate")
            {
                (await response.JsonAsync()).GetProperty("errors").EnumerateObject().ShouldBeEmpty();
            }
            else
            {
                var body = await response.JsonAsync();
                fields.Select(f => body.GetProperty(f).GetDateTimeOffset())
                    .ShouldBe([DateTimeOffset.Parse("2027-06-01T00:00:00" + offset, CultureInfo.InvariantCulture), DateTimeOffset.Parse("2027-07-01T00:00:00" + offset, CultureInfo.InvariantCulture)]);
            }
        }
    }

    [Theory]
    [InlineData("POST promotions")]
    [InlineData("PUT promotions")]
    [InlineData("POST promo-codes")]
    [InlineData("PUT promo-codes")]
    public async Task NoEnd_IsAccepted(string call)
    {
        var target = await TargetAsync(call);
        target.Body["endsAt"] = null;

        var response = await SendAsync(target);

        response.IsSuccessStatusCode.ShouldBeTrue(await response.Content.ReadAsStringAsync(Ct));
        var body = await response.JsonAsync();
        body.GetProperty("endsAt").ValueKind.ShouldBe(JsonValueKind.Null);
        (await StoredDatesAsync(target.Table, body.GetProperty("id").GetGuid())).EndsAt.ShouldBeNull();
    }

    [Theory]
    [InlineData("POST promotions")]
    [InlineData("PUT promotions")]
    [InlineData("POST promo-codes")]
    [InlineData("PUT promo-codes")]
    [InlineData("POST campaigns")]
    [InlineData("PUT campaigns")]
    [InlineData("POST campaigns/validate")]
    public async Task AMissingStart_IsStillAFieldError(string call)
    {
        var target = await TargetAsync(call);
        target.Body.Remove("startsAt").ShouldBeTrue();

        var response = await SendAsync(target);

        // validate answers 200 for every readable body.
        response.StatusCode.ShouldBe(call == "POST campaigns/validate" ? HttpStatusCode.OK : HttpStatusCode.BadRequest);
        (await response.JsonAsync()).GetProperty("errors").EnumerateObject().Select(e => e.Name).ShouldBe(["startsAt"]);
    }

    private static string[] DateFields(Target target) => target.Table == "catalog.product_variants" ? ["saleStartsAt", "saleEndsAt"] : ["startsAt", "endsAt"];

    /// <summary>Every row and version of the table, and the number of audit rows.</summary>
    private async Task<string> SnapshotAsync(string table) =>
        (await factory.QueryAsync(
            $"SELECT (SELECT md5(string_agg(t::text || t.xmin::text, ',' ORDER BY t.id)) FROM {table} t) || ' ' || (SELECT count(*) FROM platform.audit_logs)",
            r => r.GetString(0))).Single();

    private static (string? StartsAt, string? EndsAt) Dates(JsonElement body) => (body.GetProperty("startsAt").GetString(), body.GetProperty("endsAt").GetString());

    private async Task<(string? StartsAt, string? EndsAt)> StoredDatesAsync(string table, Guid id)
    {
        const string format = """YYYY-MM-DD"T"HH24:MI:SS.US""";
        return (await factory.QueryAsync(
            $"SELECT to_char(starts_at AT TIME ZONE 'UTC', '{format}'), to_char(ends_at AT TIME ZONE 'UTC', '{format}') FROM {table} WHERE id = '{id}'",
            r => (r.GetString(0), r.IsDBNull(1) ? null : r.GetString(1)))).Single();
    }

    private static Task<HttpResponseMessage> SendAsync(Target target) => target.Admin.SendRawAsync(target.Method, target.Url, target.Body.ToJsonString(), target.ETag);

    private async Task<Target> TargetAsync(string call)
    {
        var admin = await factory.SuperAdminClientAsync();
        switch (call)
        {
            case "POST promotions":
                return new(admin, HttpMethod.Post, "/api/v1/admin/promotions", null, Node(PricingTestHelpers.PromotionBody()), "pricing.promotions");
            case "POST promo-codes":
                return new(admin, HttpMethod.Post, "/api/v1/admin/promo-codes", null, Node(PricingTestHelpers.PromoCodeBody()), "pricing.promo_codes");
            case "PUT promotions":
            case "PUT promo-codes":
                {
                    var post = await TargetAsync("POST" + call[3..]);
                    var created = await SendAsync(post);
                    created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync(Ct));
                    return post with { Method = HttpMethod.Put, Url = $"{post.Url}/{(await created.JsonAsync()).GetProperty("id").GetGuid()}", ETag = created.ETag() };
                }

            case "POST campaigns":
                return new(admin, HttpMethod.Post, CampaignTestHelpers.Url, null, CampaignTestHelpers.Body(), "gamification.campaigns");
            case "POST campaigns/validate":
                return new(admin, HttpMethod.Post, CampaignTestHelpers.Url + "/validate", null, CampaignTestHelpers.Body(), "gamification.campaigns");
            case "PUT campaigns":
                {
                    var id = await admin.CampaignInAsync("Draft");
                    return new(admin, HttpMethod.Put, $"{CampaignTestHelpers.Url}/{id}", (await admin.GetCampaignAsync(id)).ETag, CampaignTestHelpers.Body(), "gamification.campaigns");
                }

            case "POST variants":
                {
                    var product = await admin.CreateProductAsync(await admin.CreateCategoryIdAsync());
                    var sale = Sale();
                    sale["name"] = "٥٠٠ جم";
                    sale["sku"] = "T-" + Guid.NewGuid().ToString("N")[..12];
                    sale["lowStockThreshold"] = 5;
                    return new(admin, HttpMethod.Post, $"/api/v1/admin/products/{product}/variants", null, sale, "catalog.product_variants");
                }

            case "PUT variants/price":
                {
                    var variant = await admin.CreateVariantAsync(await admin.CreateProductAsync(await admin.CreateCategoryIdAsync()));
                    return new(admin, HttpMethod.Put, $"/api/v1/admin/variants/{variant}/price", "\"0\"", Sale(), "catalog.product_variants");
                }

            default:
                throw new ArgumentOutOfRangeException(nameof(call), call, null);
        }
    }

    private static JsonObject Sale() => new() { ["price"] = 4500, ["salePrice"] = 4000, ["saleStartsAt"] = "2027-01-01T00:00:00Z", ["saleEndsAt"] = "2027-12-31T00:00:00Z" };

    private static JsonObject Node(object body) => JsonSerializer.SerializeToNode(body, JsonSerializerOptions.Web)!.AsObject();
}
