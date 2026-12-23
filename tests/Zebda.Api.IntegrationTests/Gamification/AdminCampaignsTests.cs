using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Zebda.Api.IntegrationTests.Infrastructure;
using static Zebda.Api.IntegrationTests.Gamification.CampaignTestHelpers;

namespace Zebda.Api.IntegrationTests.Gamification;

/// <summary>P5 B1 AC 3 (catalogue rows), 4 and 6–11 through the API: checks, lifecycle, editing, versions, the budget columns, races and the list.</summary>
[Collection(ApiCollection.Name)]
public class AdminCampaignsTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static JsonArray Ids(params Guid[] ids) => new(ids.Select(i => (JsonNode)i.ToString()).ToArray());

    private Task SetSettingAsync(string key, string json) =>
        factory.ExecuteAsync($"INSERT INTO platform.app_settings VALUES ('{key}', '{json}', gen_random_uuid(), now()) ON CONFLICT (key) DO UPDATE SET value = excluded.value");

    private async Task<long> CountAsync(string table) => (await factory.QueryAsync($"SELECT count(*) FROM {table}", r => r.GetInt64(0))).Single();

    [Fact]
    public async Task ProductsCategoriesAndBanner_MustExist_InAnyStatus()
    {
        var admin = await factory.SuperAdminClientAsync();
        var category = await admin.CreateCategoryIdAsync();
        var hiddenProduct = await admin.CreateProductAsync(category);
        var image = await admin.UploadImageIdAsync();
        var body = Body()
            .With("rules.participation.rule", "EligibleProducts")
            .With("rules.participation.eligibleProductIds", Ids(hiddenProduct))
            .With("rules.participation.eligibleCategoryIds", Ids(category))
            .With("bannerImageId", image.ToString());

        var campaign = (await admin.GetCampaignAsync(await admin.CampaignInAsync("Draft", body))).Campaign;
        campaign.GetProperty("bannerUrl").GetString().ShouldBe($"/api/v1/images/{image}/large");
        (await factory.Client().GetAsync(campaign.GetProperty("bannerUrl").GetString(), Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var unknown = Guid.CreateVersion7();
        body.With("bannerImageId", unknown.ToString())
            .With("rules.participation.eligibleProductIds", Ids(hiddenProduct, unknown))
            .With("rules.participation.eligibleCategoryIds", Ids(unknown));
        var errors = (await (await admin.PostCampaignAsync(body)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed")).GetProperty("errors");
        errors.EnumerateObject().Select(e => (e.Name, e.Value[0].GetString())).ShouldBe(
            [
                ("bannerImageId", "الصورة غير موجودة"),
                ("rules.participation.eligibleProductIds", "منتج غير موجود"),
                ("rules.participation.eligibleCategoryIds", "قسم غير موجود"),
            ],
            ignoreOrder: true);
    }

    [Fact]
    public async Task Validate_ReportsWhatCreateReports_AndWritesNothing()
    {
        var admin = await factory.SuperAdminClientAsync();
        var bad = Body(name: "x", endsAt: DateTimeOffset.UtcNow.AddDays(-1))
            .With("budgetLimit", 0)
            .With("rules.participation.minMemberSubtotal", 0)
            .With("rules.organiserReward.tiers.1.value", 3001)
            .With("rules.group", null);
        var campaigns = await CountAsync("gamification.campaigns");
        var audits = await CountAsync("platform.audit_logs");

        foreach (var body in new[] { bad, Body().With("rules", null), Body() })
        {
            (await admin.SendRawAsync(HttpMethod.Post, $"{Url}/validate", body.ToJsonString())).StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        (await CountAsync("gamification.campaigns")).ShouldBe(campaigns);
        (await CountAsync("platform.audit_logs")).ShouldBe(audits);

        var checkedBody = await (await admin.SendRawAsync(HttpMethod.Post, $"{Url}/validate", bad.ToJsonString())).JsonAsync();
        var refused = await (await admin.PostCampaignAsync(bad)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");
        JsonElement.DeepEquals(checkedBody.GetProperty("errors"), refused.GetProperty("errors")).ShouldBeTrue(checkedBody.GetRawText() + refused.GetRawText());
        checkedBody.GetProperty("errors").EnumerateObject().Select(e => e.Name).ShouldBe(
            ["name", "endsAt", "budgetLimit", "rules.participation.minMemberSubtotal", "rules.group", "rules.organiserReward.tiers[1].value", "rules.organiserReward.tiers[2].value"],
            ignoreOrder: true);
        checkedBody.GetProperty("summary").ValueKind.ShouldBe(JsonValueKind.Null);
        (await CountAsync("platform.audit_logs")).ShouldBe(audits);

        var good = await (await admin.SendRawAsync(HttpMethod.Post, $"{Url}/validate", Body().ToJsonString())).JsonAsync();
        good.GetProperty("errors").EnumerateObject().ShouldBeEmpty();
        good.GetProperty("warnings").GetArrayLength().ShouldBe(0);
        good.GetProperty("summary").GetString()!.Split('\n').Length.ShouldBe(9);
    }

    /// <summary>The settings decide, and a warning does not block saving.</summary>
    [Fact]
    public async Task Warnings_FollowTheSettings_AndDoNotBlockCreate()
    {
        var admin = await factory.SuperAdminClientAsync();
        var body = Body().With("rules.participation.rule", "CopyOrganiserCart").With("rules.group.maxMemberSubtotal", 20_000);
        try
        {
            (await WarningsAsync(body)).ShouldBe(0);
            await SetSettingAsync("discountCap", """{"maxPercentBp":2100}""");
            (await WarningsAsync(body)).ShouldBe(1);
            await SetSettingAsync("delivery", """{"flatFee":2500,"freeThreshold":50000,"minOrder":20001}""");
            (await WarningsAsync(body)).ShouldBe(2);
            (await admin.PostCampaignAsync(body)).StatusCode.ShouldBe(HttpStatusCode.Created);

            var trimmed = Body().With("rules.organiserReward.valueType", "Fixed").With("rules.organiserReward.maxAmount", 1199);
            (await WarningsAsync(trimmed)).ShouldBe(1);
            (await WarningsAsync(trimmed.With("rules.organiserReward.maxAmount", 1200))).ShouldBe(0);
        }
        finally
        {
            await factory.ResetSettingsAsync();
        }

        async Task<int> WarningsAsync(JsonObject request) =>
            (await (await admin.SendRawAsync(HttpMethod.Post, $"{Url}/validate", request.ToJsonString())).JsonAsync()).GetProperty("warnings").GetArrayLength();
    }

    [Fact]
    public async Task Lifecycle_FollowsTheTable_AndRepeatsWriteNoAudit()
    {
        var admin = await factory.SuperAdminClientAsync();
        var id = await admin.CampaignInAsync("Draft");

        await RefusedAsync("pause");
        await RefusedAsync("resume");
        await admin.CampaignActionOkAsync(id, "activate");
        (await StatusAsync()).ShouldBe(("Active", true));
        await admin.CampaignActionOkAsync(id, "activate");
        await admin.CampaignActionOkAsync(id, "resume");
        await admin.CampaignActionOkAsync(id, "pause");
        await admin.CampaignActionOkAsync(id, "pause");
        (await StatusAsync()).ShouldBe(("Paused", false));
        await RefusedAsync("activate");
        await admin.CampaignActionOkAsync(id, "resume");
        await admin.CampaignActionOkAsync(id, "end");
        await admin.CampaignActionOkAsync(id, "end");
        await RefusedAsync("activate");
        await RefusedAsync("pause");
        await RefusedAsync("resume");
        (await StatusAsync()).ShouldBe(("Ended", false));

        // Create, activate, pause, resume, end; nothing for the repeats and refusals.
        (await factory.AuditActionsAsync(id)).ShouldBe(["campaign.create", "campaign.update", "campaign.update", "campaign.update", "campaign.update"]);
        await (await admin.CampaignActionAsync(Guid.CreateVersion7(), "end")).ShouldBeProblemAsync(HttpStatusCode.NotFound, "common.not_found");

        async Task RefusedAsync(string action) =>
            await (await admin.CampaignActionAsync(id, action)).ShouldBeProblemAsync(HttpStatusCode.Conflict, "campaign.status_transition_invalid");

        async Task<(string?, bool)> StatusAsync()
        {
            var campaign = (await admin.GetCampaignAsync(id)).Campaign;
            return (campaign.GetProperty("status").GetString(), campaign.GetProperty("isLive").GetBoolean());
        }
    }

    [Fact]
    public async Task Scheduled_WaitsForItsStart_ThenActivateMakesItActive()
    {
        var admin = await factory.SuperAdminClientAsync();
        var id = await admin.CampaignInAsync("Scheduled");
        await admin.CampaignActionOkAsync(id, "activate");
        (await admin.GetCampaignAsync(id)).Campaign.GetProperty("status").GetString().ShouldBe("Scheduled");

        await factory.ExecuteAsync($"UPDATE gamification.campaigns SET starts_at = now() - interval '1 hour' WHERE id = '{id}'");
        await admin.CampaignActionOkAsync(id, "activate");

        (await admin.GetCampaignAsync(id)).Campaign.GetProperty("isLive").GetBoolean().ShouldBeTrue();
    }

    [Theory]
    [InlineData("Draft", "activate")]
    [InlineData("Paused", "resume")]
    public async Task WindowEnded_UntilALaterEndIsSaved(string status, string action)
    {
        var admin = await factory.SuperAdminClientAsync();
        var id = await admin.CampaignInAsync(status);
        await factory.ExecuteAsync($"UPDATE gamification.campaigns SET starts_at = now() - interval '2 days', ends_at = now() - interval '1 second' WHERE id = '{id}'");

        await (await admin.CampaignActionAsync(id, action)).ShouldBeProblemAsync(HttpStatusCode.Conflict, "campaign.window_ended");

        var (campaign, etag) = await admin.GetCampaignAsync(id);
        var put = await admin.PutCampaignAsync(id, campaign.ToRequest().With("endsAt", DateTimeOffset.UtcNow.AddDays(1).ToString("O")), etag);
        put.StatusCode.ShouldBe(HttpStatusCode.OK, await put.Content.ReadAsStringAsync(Ct));
        await admin.CampaignActionOkAsync(id, action);
        (await admin.GetCampaignAsync(id)).Campaign.GetProperty("status").GetString().ShouldBe("Active");
    }

    [Theory]
    [InlineData("Draft")]
    [InlineData("Scheduled")]
    public async Task BeforeTheStart_EverythingIsEditable(string status)
    {
        var admin = await factory.SuperAdminClientAsync();
        var id = await admin.CampaignInAsync(status);
        var body = Body(startsAt: DateTimeOffset.UtcNow.AddDays(-2)).With("title", "عنوان جديد").With("priority", 5).With("budgetLimit", 700).With("rules.stackable", false);

        var put = await admin.PutCampaignAsync(id, body, (await admin.GetCampaignAsync(id)).ETag);

        put.StatusCode.ShouldBe(HttpStatusCode.OK, await put.Content.ReadAsStringAsync(Ct));
        var campaign = await put.JsonAsync();
        campaign.GetProperty("status").GetString().ShouldBe(status);
        campaign.GetProperty("name").GetString().ShouldBe(body["name"]!.GetValue<string>());
        campaign.GetProperty("priority").GetInt32().ShouldBe(5);
        campaign.Long("budgetLimit").ShouldBe(700);
        campaign.GetProperty("rules").GetProperty("stackable").GetBoolean().ShouldBeFalse();
    }

    [Theory]
    [InlineData("Active")]
    [InlineData("Paused")]
    public async Task AfterTheStart_OnlyFiveFieldsAreEditable_AlsoWithALoweredCap(string status)
    {
        var admin = await factory.SuperAdminClientAsync();
        var id = await admin.CampaignInAsync(status);
        var image = await admin.UploadImageIdAsync();
        var end = "2030-01-01T00:00:00Z";
        try
        {
            // Below the top tier: the unchanged rules must not block the edits.
            await SetSettingAsync("discountCap", """{"maxPercentBp":1199}""");
            foreach (var (field, value) in new (string, JsonNode)[]
            {
                ("title", "عنوان جديد"), ("description", ""), ("bannerImageId", image.ToString()), ("endsAt", end), ("budgetLimit", 1),
            })
            {
                var (before, etag) = await admin.GetCampaignAsync(id);
                var put = await admin.PutCampaignAsync(id, before.ToRequest().With(field, value.DeepClone()), etag);
                put.StatusCode.ShouldBe(HttpStatusCode.OK, field + await put.Content.ReadAsStringAsync(Ct));
                JsonNode.DeepEquals(JsonNode.Parse((await admin.GetCampaignAsync(id)).Campaign.GetProperty(field).GetRawText()), value).ShouldBeTrue(field);
            }

            var (unchanged, version) = await admin.GetCampaignAsync(id);
            foreach (var (field, value) in new (string, JsonNode)[]
            {
                ("name", "اسم جديد"), ("startsAt", "2026-01-01T00:00:00Z"), ("priority", 11), ("rules.stackable", false), ("rules.organiserReward.tiers.2.value", 1100),
            })
            {
                var put = await admin.PutCampaignAsync(id, unchanged.ToRequest().With("title", "عنوان مرفوض").With(field, value), version);
                await put.ShouldBeProblemAsync(HttpStatusCode.Conflict, "campaign.not_editable");
            }

            var (after, sameVersion) = await admin.GetCampaignAsync(id);
            JsonElement.DeepEquals(after, unchanged).ShouldBeTrue();
            sameVersion.ShouldBe(version);

            // The open fields are still checked, the end also when it is unchanged.
            var refused = await admin.PutCampaignAsync(id, unchanged.ToRequest().With("title", "x").With("budgetLimit", 0), version);
            (await refused.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed")).GetProperty("errors").EnumerateObject().Count().ShouldBe(2);
        }
        finally
        {
            await factory.ResetSettingsAsync();
        }
    }

    [Fact]
    public async Task Ended_IsNeverEditable()
    {
        var admin = await factory.SuperAdminClientAsync();
        var id = await admin.CampaignInAsync("Ended");
        var (campaign, etag) = await admin.GetCampaignAsync(id);

        await (await admin.PutCampaignAsync(id, campaign.ToRequest(), etag)).ShouldBeProblemAsync(HttpStatusCode.Conflict, "campaign.not_editable");
        (await factory.AuditActionsAsync(id)).ShouldBe(["campaign.create", "campaign.update"]);
    }

    [Fact]
    public async Task Update_NeedsTheCurrentVersion()
    {
        var admin = await factory.SuperAdminClientAsync();
        var id = await admin.CampaignInAsync("Draft");
        var (campaign, etag) = await admin.GetCampaignAsync(id);
        var body = campaign.ToRequest();

        await (await admin.PutCampaignAsync(id, body, null)).ShouldBeProblemAsync(HttpStatusCode.PreconditionRequired, "common.precondition_required");
        await (await admin.PutCampaignAsync(Guid.CreateVersion7(), body, etag)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "common.not_found");

        for (var round = 0; round < 5; round++)
        {
            etag = (await admin.GetCampaignAsync(id)).ETag;
            var responses = await Task.WhenAll(
                admin.PutCampaignAsync(id, campaign.ToRequest().With("title", "الأول"), etag),
                admin.PutCampaignAsync(id, campaign.ToRequest().With("title", "الثاني"), etag));
            responses.Select(r => r.StatusCode).ShouldBe([HttpStatusCode.OK, HttpStatusCode.PreconditionFailed], ignoreOrder: true);
        }

        await (await admin.PutCampaignAsync(id, body, etag)).ShouldBeProblemAsync(HttpStatusCode.PreconditionFailed, "common.precondition_failed");
        (await factory.AuditActionsAsync(id)).Count(a => a == "campaign.update").ShouldBe(5);
    }

    [Theory]
    [InlineData("resume", "Active")]
    [InlineData("end", "Ended")]
    public async Task BudgetColumns_AreKeptByEveryWrite_AndTheFlagIsClearedByTheAction(string action, string status)
    {
        var admin = await factory.SuperAdminClientAsync();
        var id = await admin.CampaignInAsync("Paused");
        await factory.ExecuteAsync($"UPDATE gamification.campaigns SET reward_cost_committed = 120000, paused_by_budget = true, budget_limit = 120000 WHERE id = '{id}'");
        await admin.CampaignActionOkAsync(id, "pause");

        var (campaign, etag) = await admin.GetCampaignAsync(id);
        campaign.Long("rewardCostCommitted").ShouldBe(120_000);
        campaign.GetProperty("pausedByBudget").GetBoolean().ShouldBeTrue();
        // Below what is already committed: allowed, and it neither pauses nor resumes.
        var put = await admin.PutCampaignAsync(id, campaign.ToRequest().With("budgetLimit", 100_000), etag);
        put.StatusCode.ShouldBe(HttpStatusCode.OK, await put.Content.ReadAsStringAsync(Ct));
        (await RowAsync()).ShouldBe((120_000, true, "Paused"));

        await admin.CampaignActionOkAsync(id, action);

        (await RowAsync()).ShouldBe((120_000, false, status));
        var audits = await factory.QueryAsync($"SELECT coalesce(before::text, '') || coalesce(after::text, '') FROM platform.audit_logs WHERE entity_id = '{id}'", r => r.GetString(0));
        audits.Count.ShouldBe(5);
        audits.ShouldAllBe(a => !a.Contains("rewardCostCommitted", StringComparison.OrdinalIgnoreCase));

        async Task<(long, bool, string)> RowAsync() =>
            (await factory.QueryAsync(
                $"SELECT reward_cost_committed, paused_by_budget, status FROM gamification.campaigns WHERE id = '{id}'",
                r => (r.GetInt64(0), r.GetBoolean(1), r.GetString(2)))).Single();
    }

    [Fact]
    public async Task PauseAndEnd_InParallel_GiveOneOfTheTwoSequentialResults()
    {
        var admin = await factory.SuperAdminClientAsync();
        for (var round = 0; round < 20; round++)
        {
            var id = await admin.CampaignInAsync("Active");

            var responses = await Task.WhenAll(admin.CampaignActionAsync(id, "pause"), admin.CampaignActionAsync(id, "end"));

            // Pause first: both work. End first: pause is refused as a transition. Either way it is over.
            responses[1].StatusCode.ShouldBe(HttpStatusCode.NoContent);
            var paused = responses[0].StatusCode == HttpStatusCode.NoContent;
            if (!paused)
            {
                await responses[0].ShouldBeProblemAsync(HttpStatusCode.Conflict, "campaign.status_transition_invalid");
            }

            (await admin.GetCampaignAsync(id)).Campaign.GetProperty("status").GetString().ShouldBe("Ended");
            (await factory.AuditActionsAsync(id)).Count.ShouldBe(paused ? 4 : 3);
        }
    }

    [Fact]
    public async Task List_FiltersByNameAndStatus_NewestChangeFirst()
    {
        var admin = await factory.SuperAdminClientAsync();
        var tag = Guid.NewGuid().ToString("N")[..8];
        var first = await admin.CampaignInAsync("Draft", Body(name: $"حملة {tag} 1"));
        await admin.CampaignInAsync("Draft", Body(name: $"حملة {tag} 2"));
        await admin.CampaignInAsync("Draft", Body(name: $"100% {tag.ToUpperInvariant()}"));
        await admin.CampaignActionOkAsync(first, "activate");

        var page = await (await admin.GetAsync($"{Url}?q={tag}&pageSize=2", Ct)).JsonAsync();
        page.GetProperty("totalCount").GetInt32().ShouldBe(3);
        page.GetProperty("items").GetArrayLength().ShouldBe(2);
        var item = page.GetProperty("items")[0];
        item.GetProperty("id").GetGuid().ShouldBe(first);
        item.GetProperty("isLive").GetBoolean().ShouldBeTrue();
        item.TryGetProperty("rules", out _).ShouldBeFalse();

        var active = await (await admin.GetAsync($"{Url}?q={tag}&status=active", Ct)).JsonAsync();
        active.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetGuid()).ShouldBe([first]);
        (await (await admin.GetAsync($"{Url}?q=100%25 {tag}", Ct)).JsonAsync()).GetProperty("totalCount").GetInt32().ShouldBe(1);

        var problem = await (await admin.GetAsync($"{Url}?status=Live", Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");
        problem.GetProperty("errors").TryGetProperty("status", out _).ShouldBeTrue();
        await (await admin.GetAsync($"{Url}?q=a%00b", Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");
        await (await admin.GetAsync($"{Url}/{Guid.CreateVersion7()}", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "common.not_found");
    }

    /// <summary>
    /// 06 §1: a page after the last one is empty. With <c>int</c> arithmetic these offsets wrap to a negative number (a 500)
    /// and to 4, which shows a row of page 1 only when there are more than four campaigns.
    /// </summary>
    [Fact]
    public async Task List_APageFarPastTheEnd_IsEmpty()
    {
        var admin = await factory.SuperAdminClientAsync();
        var tag = Guid.NewGuid().ToString("N")[..8];
        for (var i = 0; i < 5; i++)
        {
            await admin.CampaignInAsync("Draft", Body(name: $"حملة {tag} {i}"));
        }

        var answers = new List<(int Page, HttpStatusCode Status, int? Items, int? Total)>();
        int[] pages = [1, 2, 21_474_838, 42_949_674, int.MaxValue];
        foreach (var page in pages)
        {
            var response = await admin.GetAsync($"{Url}?q={tag}&pageSize=100&page={page}", Ct);
            var isOk = response.StatusCode == HttpStatusCode.OK;
            var body = await response.JsonAsync();
            answers.Add((page, response.StatusCode, isOk ? body.GetProperty("items").GetArrayLength() : null, isOk ? body.GetProperty("totalCount").GetInt32() : null));
        }

        answers.ShouldBe(pages.Select(page => (page, HttpStatusCode.OK, (int?)(page == 1 ? 5 : 0), (int?)5)));
    }

    [Fact]
    public async Task List_CampaignsChangedAtTheSameMoment_AreOrderedById()
    {
        var admin = await factory.SuperAdminClientAsync();
        var tag = Guid.NewGuid().ToString("N")[..8];
        var ids = new List<Guid>();
        for (var i = 0; i < 5; i++)
        {
            ids.Add(await admin.CampaignInAsync("Draft", Body(name: $"حملة {tag} {i}")));
        }

        // Newest id first, so the rows lie in the table in the opposite order.
        foreach (var id in Enumerable.Reverse(ids))
        {
            await factory.ExecuteAsync($"UPDATE gamification.campaigns SET updated_at = '2026-12-01T10:00:00Z' WHERE id = '{id}'");
        }

        var listed = new List<Guid>();
        foreach (var page in new[] { 1, 2, 3 })
        {
            listed.AddRange((await ItemsAsync(admin, $"q={tag}&pageSize=2&page={page}")).Select(c => c.GetProperty("id").GetGuid()));
        }

        listed.ShouldBe(ids);
    }

    /// <summary><c>%</c>, <c>_</c> and <c>\</c> are wildcards or the escape character of <c>LIKE</c>.</summary>
    [Theory]
    [InlineData("%")]
    [InlineData("_")]
    [InlineData("\\")]
    public async Task List_WildcardsInQ_MatchOnlyThemselves(string character)
    {
        var admin = await factory.SuperAdminClientAsync();
        var tag = Guid.NewGuid().ToString("N")[..8];
        foreach (var other in new[] { "%", "_", "\\", "-" })
        {
            await admin.CampaignInAsync("Draft", Body(name: $"{tag}{other}حملة"));
        }

        var found = await ItemsAsync(admin, $"q={CatalogTestHelpers.Q(tag + character)}");

        found.Select(c => c.GetProperty("name").GetString()).ShouldBe([$"{tag}{character}حملة"]);
    }

    [Fact]
    public async Task List_IsLive_OnlyWithinTheDates()
    {
        var admin = await factory.SuperAdminClientAsync();
        var tag = Guid.NewGuid().ToString("N")[..8];
        foreach (var (name, starts, ends) in new[] { ("قبل", "1 day", "2 days"), ("خلال", "-1 day", "1 day"), ("بعد", "-2 days", "-1 day") })
        {
            // Only time passing leaves a campaign Active outside its dates, so the row is changed directly.
            var id = await admin.CampaignInAsync("Active", Body(name: $"{name} {tag}"));
            await factory.ExecuteAsync($"UPDATE gamification.campaigns SET starts_at = now() + interval '{starts}', ends_at = now() + interval '{ends}' WHERE id = '{id}'");
        }

        var items = await ItemsAsync(admin, $"q={tag}&status=Active");

        items.Select(c => (c.GetProperty("name").GetString()!.Split(' ')[0], c.GetProperty("isLive").GetBoolean()))
            .ShouldBe([("قبل", false), ("خلال", true), ("بعد", false)], ignoreOrder: true);
    }

    private static async Task<List<JsonElement>> ItemsAsync(HttpClient admin, string query)
    {
        var response = await admin.GetAsync($"{Url}?{query}", Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        return [.. (await response.JsonAsync()).GetProperty("items").EnumerateArray()];
    }
}
