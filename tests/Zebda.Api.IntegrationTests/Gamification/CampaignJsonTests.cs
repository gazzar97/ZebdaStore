using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Zebda.Api.IntegrationTests.Infrastructure;
using static Zebda.Api.IntegrationTests.Gamification.CampaignTestHelpers;

namespace Zebda.Api.IntegrationTests.Gamification;

/// <summary>P5 B1 AC 1, 2, 4 and 12: the rules as JSON, from the request to the row and back.</summary>
[Collection(ApiCollection.Name)]
public class CampaignJsonTests(ZebdaApiFactory factory)
{
    private const string Required = "هذا الجزء من قواعد الحملة مطلوب";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static JsonElement Example => JsonDocument.Parse(ExampleRules).RootElement;

    [Theory]
    [InlineData("Draft")]
    [InlineData("Active")]
    public async Task ExampleOf08_RoundTrips_AndCanBeSentBack(string status)
    {
        var admin = await factory.SuperAdminClientAsync();
        var created = await admin.PostCampaignAsync(Body());
        created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync(Ct));
        var answer = await created.JsonAsync();
        var id = answer.GetProperty("id").GetGuid();
        created.Headers.Location!.ToString().ShouldBe($"{Url}/{id}");
        created.ETag().ShouldNotBeNullOrEmpty();
        answer.GetProperty("type").GetString().ShouldBe("GroupOrder");
        answer.GetProperty("status").GetString().ShouldBe("Draft");
        answer.GetProperty("rulesSummary").GetString()!.ShouldStartWith("كل صديق يضيف منتجات بقيمة 100 جنيه على الأقل يُحسب في المكافأة.\nيحصل صاحب الطلب على خصم فوري");
        if (status == "Active")
        {
            await admin.CampaignActionOkAsync(id, "activate");
        }

        var (campaign, etag) = await admin.GetCampaignAsync(id);
        // Same values; the member order of the answer is the one of the records.
        JsonElement.DeepEquals(campaign.GetProperty("rules"), Example).ShouldBeTrue(campaign.GetProperty("rules").GetRawText());
        campaign.GetProperty("rules").EnumerateObject().Select(p => p.Name).ShouldBe(Example.EnumerateObject().Select(p => p.Name));

        var row = (await factory.QueryAsync($"SELECT rules::text, rules_version FROM gamification.campaigns WHERE id = '{id}'", r => (Rules: r.GetString(0), Version: r.GetInt32(1)))).Single();
        JsonElement.DeepEquals(JsonDocument.Parse(row.Rules).RootElement, Example).ShouldBeTrue(row.Rules);
        row.Version.ShouldBe(1);
        var audited = (await factory.QueryAsync($"SELECT after::text FROM platform.audit_logs WHERE entity_id = '{id}' AND action = 'campaign.create'", r => r.GetString(0))).Single();
        var after = JsonDocument.Parse(audited).RootElement;
        JsonElement.DeepEquals(after.GetProperty("rules"), Example).ShouldBeTrue(audited);
        after.GetProperty("status").GetString().ShouldBe("Draft");
        after.GetProperty("type").GetString().ShouldBe("GroupOrder");

        var put = await admin.PutCampaignAsync(id, campaign.ToRequest(), etag);

        put.StatusCode.ShouldBe(HttpStatusCode.OK, await put.Content.ReadAsStringAsync(Ct));
        put.ETag().ShouldNotBe(etag);
        JsonElement.DeepEquals((await put.JsonAsync()).GetProperty("rules"), Example).ShouldBeTrue();
    }

    [Fact]
    public async Task EnumNames_AreReadInAnyCase_OrAsNumbers_AndStoredAsDeclared()
    {
        var admin = await factory.SuperAdminClientAsync();
        var body = Body().With("rules.participation.rule", "minmembersubtotal").With("rules.eligibility.invitees", "ANYCUSTOMER").With("rules.organiserReward.kind", 0);

        var id = await admin.CampaignInAsync("Draft", body);

        var rules = (await factory.QueryAsync($"SELECT rules::text FROM gamification.campaigns WHERE id = '{id}'", r => r.GetString(0))).Single();
        JsonElement.DeepEquals(JsonDocument.Parse(rules).RootElement, Example).ShouldBeTrue(rules);
    }

    [Fact]
    public async Task InviteeReward_MayBeAbsent_AndComesBackAsNull()
    {
        var admin = await factory.SuperAdminClientAsync();

        var id = await admin.CampaignInAsync("Active", Body().Without("rules.inviteeReward").With("rules.group.maxMemberSubtotal", null));

        var (campaign, etag) = await admin.GetCampaignAsync(id);
        campaign.GetProperty("rules").GetProperty("inviteeReward").ValueKind.ShouldBe(JsonValueKind.Null);
        campaign.GetProperty("rules").GetProperty("group").GetProperty("maxMemberSubtotal").ValueKind.ShouldBe(JsonValueKind.Null);
        (await admin.PutCampaignAsync(id, campaign.ToRequest(), etag)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await admin.PutCampaignAsync(id, campaign.ToRequest().Without("rules.inviteeReward"), (await admin.GetCampaignAsync(id)).ETag)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    /// <summary>The path to break and the JSON to put there; <c>null</c> removes the member.</summary>
    public static TheoryData<string, string?> ShapeErrors
    {
        get
        {
            var data = new TheoryData<string, string?>
            {
                { "rules.extra", "1" },
                { "rules.participation.extra", "1" },
                { "rules.eligibility.extra", "1" },
                { "rules.group.extra", "1" },
                { "rules.organiserReward.extra", "1" },
                { "rules.organiserReward.tiers.0.extra", "1" },
                { "rules.inviteeReward.extra", "null" },
                { "rules.version", "null" },
                { "rules.version", "\"1\"" },
                { "rules.version", "1.5" },
                { "rules.stackable", "null" },
                { "rules.stackable", "\"true\"" },
                { "rules.participation.minMemberSubtotal", "null" },
                { "rules.participation.minMemberSubtotal", "\"10000\"" },
                { "rules.participation.rule", "null" },
                { "rules.participation.rule", "\"Everything\"" },
                { "rules.participation.eligibleProductIds", "[null]" },
                { "rules.participation.eligibleProductIds", "[\"x\"]" },
                { "rules.participation.eligibleCategoryIds", "[null]" },
                { "rules.organiserReward.tiers", "[null]" },
                { "rules.organiserReward.tiers", "[{\"qualifyingMembers\":1,\"value\":500},null]" },
                { "rules.organiserReward.tiers", "{}" },
                { "rules.organiserReward.tiers.0.value", "null" },
                { "rules.organiserReward.kind", "\"Later\"" },
                { "rules.group.maxMemberSubtotal", "\"5\"" },
                { "rules.inviteeReward.enabled", "null" },
                { "rules.group", "[]" },
                { "rules", "\"x\"" },
                { "rules", "{}" },
            };
            foreach (var section in Example.EnumerateObject())
            {
                if (section.Name != "inviteeReward")
                {
                    data.Add($"rules.{section.Name}", null);
                }

                if (section.Value.ValueKind == JsonValueKind.Object)
                {
                    foreach (var member in section.Value.EnumerateObject())
                    {
                        data.Add($"rules.{section.Name}.{member.Name}", null);
                    }
                }
            }

            data.Add("rules.organiserReward.tiers.0.qualifyingMembers", null);
            data.Add("rules.organiserReward.tiers.0.value", null);
            return data;
        }
    }

    [Fact]
    public async Task ShapeErrors_Give400WithoutErrors()
    {
        var admin = await factory.SuperAdminClientAsync();
        ShapeErrors.Count.ShouldBeGreaterThan(50);
        foreach (var (path, json) in ShapeErrors.Select(r => r.Data))
        {
            var body = json is null ? Body().Without(path) : Body().With(path, JsonNode.Parse(json));
            foreach (var url in new[] { Url, $"{Url}/validate" })
            {
                var response = await admin.SendRawAsync(HttpMethod.Post, url, body.ToJsonString());

                response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, $"{url} {path} = {json}");
                var problem = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");
                problem.TryGetProperty("errors", out _).ShouldBeFalse($"{path} = {json}");
            }
        }
    }

    [Theory]
    [InlineData("rules")]
    [InlineData("rules.participation")]
    [InlineData("rules.eligibility")]
    [InlineData("rules.group")]
    [InlineData("rules.organiserReward")]
    [InlineData("rules.participation.eligibleProductIds")]
    [InlineData("rules.participation.eligibleCategoryIds")]
    [InlineData("rules.organiserReward.tiers")]
    public async Task NullSectionsAndLists_Give400WithTheirPath(string path)
    {
        var admin = await factory.SuperAdminClientAsync();
        var id = await admin.CampaignInAsync("Draft");
        var body = Body().With(path, null);

        foreach (var response in new[] { await admin.PostCampaignAsync(body), await admin.PutCampaignAsync(id, body, (await admin.GetCampaignAsync(id)).ETag) })
        {
            var problem = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");
            problem.GetProperty("errors").EnumerateObject().Single().Name.ShouldBe(path);
            problem.GetProperty("errors").GetProperty(path)[0].GetString().ShouldBe(Required);
        }
    }

    [Fact]
    public async Task UndefinedEnumNumber_AndNullTexts_AreValueErrors()
    {
        var admin = await factory.SuperAdminClientAsync();

        var response = await admin.PostCampaignAsync(Body().With("name", null).With("title", null).With("description", null).With("rules.organiserReward.kind", 9));

        var errors = (await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed")).GetProperty("errors");
        errors.EnumerateObject().Select(e => e.Name).ShouldBe(["name", "title", "rules.organiserReward.kind"], ignoreOrder: true);
    }

    [Fact]
    public async Task UnknownMembersOutsideTheRules_AreIgnored()
    {
        var admin = await factory.SuperAdminClientAsync();

        (await admin.PostCampaignAsync(Body().With("status", "Active").With("extra", 1))).StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Dates_WithAnOffset_AreStoredAsTheSameUtcMoment()
    {
        var admin = await factory.SuperAdminClientAsync();
        var id = await admin.CampaignInAsync("Draft", Body().With("startsAt", "2027-01-10T12:00:00.1234567+02:00").With("endsAt", "2027-02-10T00:30:00+02:00"));

        var (campaign, etag) = await admin.GetCampaignAsync(id);
        campaign.GetProperty("startsAt").GetString().ShouldBe("2027-01-10T10:00:00.123456Z");
        campaign.GetProperty("endsAt").GetString().ShouldBe("2027-02-09T22:30:00Z");
        var stored = await factory.QueryAsync($"SELECT starts_at FROM gamification.campaigns WHERE id = '{id}'", r => r.GetFieldValue<DateTimeOffset>(0));
        stored.Single().ShouldBe(new DateTimeOffset(2027, 1, 10, 10, 0, 0, TimeSpan.Zero).AddTicks(1_234_560));

        // The same moment written another way is not a change once the campaign runs.
        await factory.ExecuteAsync($"UPDATE gamification.campaigns SET status = 'Active' WHERE id = '{id}'");
        etag = (await admin.GetCampaignAsync(id)).ETag;
        (await admin.PutCampaignAsync(id, campaign.ToRequest().With("startsAt", "2027-01-10T12:00:00.1234567+02:00"), etag)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
