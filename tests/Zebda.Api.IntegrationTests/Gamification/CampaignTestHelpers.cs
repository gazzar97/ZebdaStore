using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Zebda.Api.IntegrationTests.Infrastructure;

namespace Zebda.Api.IntegrationTests.Gamification;

/// <summary>Campaign bodies as JSON nodes, so a test can remove, add or break any member.</summary>
internal static class CampaignTestHelpers
{
    public const string Url = "/api/v1/admin/campaigns";

    /// <summary>The example of docs/08 §3, copied.</summary>
    public const string ExampleRules =
        """
        {
          "version": 1,
          "participation": {
            "rule": "MinMemberSubtotal",
            "minMemberSubtotal": 10000,
            "eligibleProductIds": [],
            "eligibleCategoryIds": [],
            "minEligibleQuantity": 1
          },
          "eligibility": {
            "invitees": "AnyCustomer",
            "maxRewardedGroupsPerOrganiser": 3,
            "periodDays": 30,
            "maxTimesSamePairRewarded": 2
          },
          "group": {
            "joinWindowMinutes": 120,
            "maxMembers": 5,
            "maxMemberSubtotal": 100000,
            "minQualifyingMembersToCheckout": 0
          },
          "organiserReward": {
            "kind": "Instant",
            "valueType": "Percent",
            "basis": "GroupSubtotal",
            "tiers": [
              { "qualifyingMembers": 1, "value": 500 },
              { "qualifyingMembers": 2, "value": 800 },
              { "qualifyingMembers": 4, "value": 1200 }
            ],
            "maxAmount": 15000,
            "creditExpiryDays": 90
          },
          "inviteeReward": {
            "enabled": false,
            "valueType": "Fixed",
            "value": 2000,
            "creditExpiryDays": 30
          },
          "stackable": true
        }
        """;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>Started an hour ago, ends in 30 days.</summary>
    public static JsonObject Body(string? name = null, DateTimeOffset? startsAt = null, DateTimeOffset? endsAt = null) => new()
    {
        ["name"] = name ?? CatalogTestHelpers.Unique("حملة"),
        ["title"] = "اطلب مع صحابك",
        ["description"] = "وفر أكتر\nمع أصحابك",
        ["bannerImageId"] = null,
        ["startsAt"] = (startsAt ?? DateTimeOffset.UtcNow.AddHours(-1)).ToString("O"),
        ["endsAt"] = (endsAt ?? DateTimeOffset.UtcNow.AddDays(30)).ToString("O"),
        ["priority"] = 10,
        ["budgetLimit"] = null,
        ["rules"] = JsonNode.Parse(ExampleRules),
    };

    /// <summary>The value at a dotted path; list items by index (<c>rules.organiserReward.tiers.0.value</c>).</summary>
    public static JsonObject With(this JsonObject body, string path, JsonNode? value)
    {
        var (parent, last) = Parent(body, path);
        if (parent is JsonArray list)
        {
            list[int.Parse(last, System.Globalization.CultureInfo.InvariantCulture)] = value;
        }
        else
        {
            parent[last] = value;
        }

        return body;
    }

    public static JsonObject Without(this JsonObject body, string path)
    {
        var (parent, last) = Parent(body, path);
        parent.AsObject().Remove(last).ShouldBeTrue(path);
        return body;
    }

    public static async Task<HttpResponseMessage> SendRawAsync(this HttpClient client, HttpMethod method, string url, string json, string? ifMatch = null)
    {
        using var request = new HttpRequestMessage(method, url) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        if (ifMatch is not null)
        {
            request.Headers.TryAddWithoutValidation("If-Match", ifMatch);
        }

        return await client.SendAsync(request, Ct);
    }

    public static Task<HttpResponseMessage> PostCampaignAsync(this HttpClient admin, JsonObject body) => admin.SendRawAsync(HttpMethod.Post, Url, body.ToJsonString());

    public static Task<HttpResponseMessage> PutCampaignAsync(this HttpClient admin, Guid id, JsonObject body, string? ifMatch) =>
        admin.SendRawAsync(HttpMethod.Put, $"{Url}/{id}", body.ToJsonString(), ifMatch);

    public static Task<HttpResponseMessage> CampaignActionAsync(this HttpClient admin, Guid id, string action) => admin.PostAsync($"{Url}/{id}/{action}", null, Ct);

    public static async Task CampaignActionOkAsync(this HttpClient admin, Guid id, string action)
    {
        var response = await admin.CampaignActionAsync(id, action);
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync(Ct));
    }

    /// <summary>A saved campaign brought to a status through the API.</summary>
    public static async Task<Guid> CampaignInAsync(this HttpClient admin, string status, JsonObject? body = null)
    {
        body ??= status == "Scheduled" ? Body(startsAt: DateTimeOffset.UtcNow.AddDays(1)) : Body();
        var response = await admin.PostCampaignAsync(body);
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync(Ct));
        var id = (await response.JsonAsync()).GetProperty("id").GetGuid();
        string[] actions = status switch
        {
            "Draft" => [],
            "Scheduled" or "Active" => ["activate"],
            "Paused" => ["activate", "pause"],
            _ => ["end"],
        };
        foreach (var action in actions)
        {
            await admin.CampaignActionOkAsync(id, action);
        }

        (await admin.GetCampaignAsync(id)).Campaign.GetProperty("status").GetString().ShouldBe(status);
        return id;
    }

    public static async Task<(JsonElement Campaign, string ETag)> GetCampaignAsync(this HttpClient admin, Guid id)
    {
        var response = await admin.GetAsync($"{Url}/{id}", Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        return (await response.JsonAsync(), response.ETag());
    }

    /// <summary>The request fields of a <c>GET</c> answer, as an admin UI sends them back.</summary>
    public static JsonObject ToRequest(this JsonElement campaign)
    {
        var body = new JsonObject();
        foreach (var name in new[] { "name", "title", "description", "bannerImageId", "startsAt", "endsAt", "priority", "budgetLimit", "rules" })
        {
            body[name] = JsonNode.Parse(campaign.GetProperty(name).GetRawText());
        }

        return body;
    }

    public static Task<List<string>> AuditActionsAsync(this ZebdaApiFactory factory, Guid id) =>
        factory.QueryAsync($"SELECT action FROM platform.audit_logs WHERE entity_id = '{id}' ORDER BY created_at, id", r => r.GetString(0));

    private static (JsonNode Parent, string Last) Parent(JsonObject body, string path)
    {
        var parts = path.Split('.');
        JsonNode node = body;
        foreach (var part in parts[..^1])
        {
            node = (node is JsonArray list ? list[int.Parse(part, System.Globalization.CultureInfo.InvariantCulture)] : node[part])!;
        }

        return (node, parts[^1]);
    }
}
