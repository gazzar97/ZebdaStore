using System.Text.Json;
using Zebda.Api.IntegrationTests.Infrastructure;

namespace Zebda.Api.IntegrationTests.Gamification;

/// <summary>P5 B1 AC 15: the committed OpenAPI document contains the nine campaign operations and the strict rules schemas.</summary>
public class CampaignsOpenApiTests
{
    private const string Root = "/api/v1/admin/campaigns";

    public static TheoryData<string, string, string, string[]> Operations => new()
    {
        { "get", Root, "AdminListCampaigns", ["200", "400", "401", "403"] },
        { "get", Root + "/{id}", "AdminGetCampaign", ["200", "401", "403", "404"] },
        { "post", Root, "AdminCreateCampaign", ["201", "400", "401", "403"] },
        { "put", Root + "/{id}", "AdminUpdateCampaign", ["200", "400", "401", "403", "404", "409", "412", "428"] },
        { "post", Root + "/validate", "AdminValidateCampaign", ["200", "400", "401", "403"] },
        { "post", Root + "/{id}/activate", "AdminActivateCampaign", ["204", "401", "403", "404", "409"] },
        { "post", Root + "/{id}/pause", "AdminPauseCampaign", ["204", "401", "403", "404", "409"] },
        { "post", Root + "/{id}/resume", "AdminResumeCampaign", ["204", "401", "403", "404", "409"] },
        { "post", Root + "/{id}/end", "AdminEndCampaign", ["204", "401", "403", "404", "409"] },
    };

    private static readonly Lazy<JsonElement> Document = new(() =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(RepositoryRoot(), "src", "Zebda.ApiClient", "openapi", "v1.json"))).RootElement.Clone());

    private static JsonElement Schema(string name) => Document.Value.GetProperty("components").GetProperty("schemas").GetProperty(name);

    private static JsonElement Operation(string method, string path) => Document.Value.GetProperty("paths").GetProperty(path).GetProperty(method);

    [Fact]
    public void ThereAreNineOperations() =>
        Document.Value.GetProperty("paths").EnumerateObject().Where(p => p.Name.StartsWith(Root, StringComparison.Ordinal)).Sum(p => p.Value.EnumerateObject().Count()).ShouldBe(Operations.Count);

    [Theory]
    [MemberData(nameof(Operations))]
    public void Operation_IsDocumented(string method, string path, string operationId, string[] answers)
    {
        var operation = Operation(method, path);

        operation.GetProperty("operationId").GetString().ShouldBe(operationId);
        operation.GetProperty("tags").EnumerateArray().Select(t => t.GetString()).ShouldBe(["AdminCampaigns"]);
        ProblemAssertions.IsArabic(operation.GetProperty("summary").GetString()).ShouldBeTrue();
        operation.GetProperty("security").EnumerateArray().Single().EnumerateObject().Single().Name.ShouldBe("Admin");
        operation.GetProperty("responses").EnumerateObject().Select(r => r.Name).ShouldBe(answers, ignoreOrder: true);
    }

    [Fact]
    public void Versions_AreHeaders()
    {
        Operation("get", Root + "/{id}").GetProperty("responses").GetProperty("200").GetProperty("headers").TryGetProperty("ETag", out _).ShouldBeTrue();
        Operation("post", Root).GetProperty("responses").GetProperty("201").GetProperty("headers").TryGetProperty("ETag", out _).ShouldBeTrue();
        var put = Operation("put", Root + "/{id}");
        put.GetProperty("responses").GetProperty("200").GetProperty("headers").TryGetProperty("ETag", out _).ShouldBeTrue();
        put.GetProperty("parameters").EnumerateArray().Single(p => p.GetProperty("name").GetString() == "If-Match").GetProperty("required").GetBoolean().ShouldBeTrue();
    }

    [Theory]
    [InlineData("CampaignRules", new[] { "version", "participation", "eligibility", "group", "organiserReward", "stackable" })]
    [InlineData("ParticipationRules", new[] { "rule", "minMemberSubtotal", "eligibleProductIds", "eligibleCategoryIds", "minEligibleQuantity" })]
    [InlineData("EligibilityRules", new[] { "invitees", "maxRewardedGroupsPerOrganiser", "periodDays", "maxTimesSamePairRewarded" })]
    [InlineData("GroupRules", new[] { "joinWindowMinutes", "maxMembers", "maxMemberSubtotal", "minQualifyingMembersToCheckout" })]
    [InlineData("OrganiserReward", new[] { "kind", "valueType", "basis", "tiers", "maxAmount", "creditExpiryDays" })]
    [InlineData("RewardTier", new[] { "qualifyingMembers", "value" })]
    [InlineData("InviteeReward", new[] { "enabled", "valueType", "value", "creditExpiryDays" })]
    public void RulesSchemas_AreStrict(string name, string[] required)
    {
        Schema(name).GetProperty("additionalProperties").GetBoolean().ShouldBeFalse();
        Schema(name).GetProperty("required").EnumerateArray().Select(r => r.GetString()).ShouldBe(required, ignoreOrder: true);
    }

    [Theory]
    [InlineData("CampaignStatus", new[] { "Draft", "Scheduled", "Active", "Paused", "Ended" })]
    [InlineData("CampaignType", new[] { "GroupOrder" })]
    [InlineData("ParticipationRule", new[] { "CopyOrganiserCart", "MinMemberSubtotal", "EligibleProducts" })]
    [InlineData("InviteeEligibility", new[] { "NewCustomersOnly", "AnyCustomer" })]
    [InlineData("OrganiserRewardKind", new[] { "Instant", "Credit" })]
    [InlineData("RewardValueType", new[] { "Percent", "Fixed" })]
    [InlineData("RewardBasis", new[] { "GroupSubtotal", "OrganiserItemsSubtotal" })]
    public void Enums_AreStrings(string name, string[] values)
    {
        Schema(name).GetProperty("type").GetString().ShouldBe("string");
        Schema(name).GetProperty("enum").EnumerateArray().Select(e => e.GetString()).ShouldBe(values);
    }

    [Fact]
    public void NullableMembersAndStatusFilter_MatchTheSpecification()
    {
        foreach (var (schema, property, isNullable) in new[]
        {
            ("GroupRules", "maxMemberSubtotal", true), ("CampaignRules", "inviteeReward", true), ("CampaignRules", "group", false),
            ("AdminCampaignResponse", "bannerUrl", true), ("AdminCampaignResponse", "budgetLimit", true), ("AdminCampaignResponse", "rules", false),
            ("CampaignValidationResponse", "summary", true), ("CampaignRequest", "description", true),
        })
        {
            Schema(schema).GetProperty("properties").GetProperty(property).GetRawText().Contains("\"null\"", StringComparison.Ordinal).ShouldBe(isNullable, $"{schema}.{property}");
        }

        Operation("get", Root).GetProperty("parameters").EnumerateArray().Single(p => p.GetProperty("name").GetString() == "status")
            .GetProperty("schema").GetRawText().ShouldContain("#/components/schemas/CampaignStatus");
    }

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Zebda.sln")))
        {
            directory = directory.Parent;
        }

        return directory!.FullName;
    }
}
