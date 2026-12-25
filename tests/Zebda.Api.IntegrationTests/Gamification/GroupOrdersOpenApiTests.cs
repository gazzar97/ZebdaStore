using System.Text.Json;
using Zebda.Api.IntegrationTests.Infrastructure;

namespace Zebda.Api.IntegrationTests.Gamification;

/// <summary>P5 B3c AC 15, B3d AC 11: the committed OpenAPI document has the group operations and the active campaigns, from which both clients are generated.</summary>
public class GroupOrdersOpenApiTests
{
    private const string Root = GroupTestHelpers.Url;

    public static TheoryData<string, string, string, string[]> Operations => new()
    {
        { "post", Root, "CreateGroupOrder", ["201", "400", "401", "403", "409", "429"] },
        { "get", Root + "/mine", "ListMyGroupOrders", ["200", "400", "401", "403", "429"] },
        { "get", Root + "/{id}", "GetGroupOrder", ["200", "401", "403", "404", "429"] },
        { "get", Root + "/invite/{code}", "GetGroupInvite", ["200", "404", "429"] },
        { "post", Root + "/invite/{code}/join", "JoinGroupOrder", ["200", "401", "403", "404", "409", "429"] },
        { "put", Root + "/{id}/items/{variantId}", "SetGroupOrderItem", ["200", "400", "401", "403", "404", "409", "429"] },
        { "delete", Root + "/{id}/items/{variantId}", "RemoveGroupOrderItem", ["200", "401", "403", "404", "409", "429"] },
        { "post", Root + "/{id}/leave", "LeaveGroupOrder", ["204", "401", "403", "404", "409", "429"] },
        { "delete", Root + "/{id}/members/{memberId}", "RemoveGroupOrderMember", ["200", "401", "403", "404", "409", "429"] },
        { "delete", Root + "/{id}/members/{memberId}/items/{variantId}", "RemoveGroupOrderMemberItem", ["200", "401", "403", "404", "409", "429"] },
        { "post", Root + "/{id}/cancel", "CancelGroupOrder", ["204", "401", "403", "404", "409", "429"] },
    };

    private static readonly Lazy<JsonElement> Document = new(() =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(RepositoryRoot(), "src", "Zebda.ApiClient", "openapi", "v1.json"))).RootElement.Clone());

    private static JsonElement Schemas => Document.Value.GetProperty("components").GetProperty("schemas");

    private static JsonElement Property(string schema, string property) => Schemas.GetProperty(schema).GetProperty("properties").GetProperty(property);

    private static JsonElement Operation(string method, string path) => Document.Value.GetProperty("paths").GetProperty(path).GetProperty(method);

    private static string Answer(JsonElement operation, string status, string mediaType) =>
        operation.GetProperty("responses").GetProperty(status).GetProperty("content").GetProperty(mediaType).GetProperty("schema").GetRawText();

    private static string Reference(string schema) => $$"""{"$ref":"#/components/schemas/{{schema}}"}""";

    private static string Compact(JsonElement element) => JsonSerializer.Serialize(element);

    [Fact]
    public void ThereAreElevenOperations() =>
        Document.Value.GetProperty("paths").EnumerateObject().Where(p => p.Name.StartsWith(Root, StringComparison.Ordinal)).Sum(p => p.Value.EnumerateObject().Count()).ShouldBe(11);

    [Theory]
    [MemberData(nameof(Operations))]
    public void Operation_IsDocumented(string method, string path, string operationId, string[] answers)
    {
        var operation = Operation(method, path);

        operation.GetProperty("operationId").GetString().ShouldBe(operationId);
        operation.GetProperty("tags").EnumerateArray().Select(t => t.GetString()).ShouldBe(["GroupOrders"]);
        ProblemAssertions.IsArabic(operation.GetProperty("summary").GetString()).ShouldBeTrue();
        if (operationId == "GetGroupInvite")
        {
            operation.TryGetProperty("security", out _).ShouldBeFalse();
        }
        else
        {
            operation.GetProperty("security").EnumerateArray().Single().EnumerateObject().Single().Name.ShouldBe("Customer");
        }

        operation.GetProperty("responses").EnumerateObject().Select(r => r.Name).ShouldBe(answers, ignoreOrder: true);
        if (answers[0] != "204")
        {
            Answer(operation, answers[0], "application/json").ShouldContain($"/{operationId switch { "ListMyGroupOrders" => "PagedResponseOfGroupOrderSummary", "GetGroupInvite" => "GroupInvitePreview", _ => "GroupOrderResponse" }}\"");
        }
    }

    [Fact]
    public void ActiveCampaigns_AreForEverybody()
    {
        var operation = Operation("get", "/api/v1/campaigns/active");

        operation.GetProperty("operationId").GetString().ShouldBe("ListActiveCampaigns");
        operation.GetProperty("tags").EnumerateArray().Select(t => t.GetString()).ShouldBe(["Campaigns"]);
        ProblemAssertions.IsArabic(operation.GetProperty("summary").GetString()).ShouldBeTrue();
        operation.TryGetProperty("security", out _).ShouldBeFalse();
        operation.GetProperty("responses").EnumerateObject().Select(r => r.Name).ShouldBe(["200", "429"]);
        var list = $$"""{"type":"array","items":{{Reference("ActiveCampaign")}}}""";
        Compact(operation.GetProperty("responses").GetProperty("200").GetProperty("content").GetProperty("application/json").GetProperty("schema")).ShouldBe(list);
        Compact(Property("HomeResponse", "campaigns")).ShouldBe(list);
    }

    /// <summary>Only create and join say which group the caller is already in.</summary>
    [Fact]
    public void GroupProblem_IsTheConflictOfCreateAndJoin()
    {
        foreach (var (method, path, operationId, answers) in Operations.Select(o => o.Data).Where(o => o.Item4.Contains("409")))
        {
            Answer(Operation(method, path), "409", "application/problem+json").ShouldContain(operationId is "CreateGroupOrder" or "JoinGroupOrder" ? "/GroupProblem\"" : "/ProblemDetails\"");
        }

        var parts = Schemas.GetProperty("GroupProblem").GetProperty("allOf");
        Compact(parts[0]).ShouldBe(Reference("ProblemDetails"));
        Compact(parts[1].GetProperty("properties")).ShouldBe("""{"groupOrderId":{"type":"string","format":"uuid"}}""");
        parts[1].TryGetProperty("required", out _).ShouldBeFalse();
    }

    /// <summary>The server accepts an empty body only to name the missing field, so a client must send one.</summary>
    [Theory]
    [InlineData("post", "", "CreateGroupOrderRequest", """{"campaignId":{"type":"string","format":"uuid"}}""", "campaignId")]
    [InlineData("put", "/{id}/items/{variantId}", "SetGroupItemRequest", """{"quantity":{"type":"integer","format":"int32"}}""", "quantity")]
    public void Bodies_AreRequired(string method, string path, string schema, string properties, string required)
    {
        var body = Operation(method, Root + path).GetProperty("requestBody");

        body.GetProperty("required").GetBoolean().ShouldBeTrue();
        Compact(body.GetProperty("content").GetProperty("application/json").GetProperty("schema")).ShouldBe(Reference(schema));
        Compact(Schemas.GetProperty(schema).GetProperty("properties")).ShouldBe(properties);
        Schemas.GetProperty(schema).GetProperty("required").EnumerateArray().Select(r => r.GetString()).ShouldBe([required]);
    }

    [Theory]
    [InlineData("GroupOrderStatus", new[] { "Open", "CheckedOut", "Expired", "Cancelled" })]
    [InlineData("GroupMemberRole", new[] { "Organiser", "Member" })]
    [InlineData("JoinChannel", new[] { "App", "Web" })]
    [InlineData("GroupQualification", new[] { "Qualifies", "NotYet", "NotEligible" })]
    [InlineData("RewardKind", new[] { "InstantPercent", "InstantFixed", "Credit" })]
    public void Enums_AreStrings(string name, string[] values)
    {
        Schemas.GetProperty(name).GetProperty("type").GetString().ShouldBe("string");
        Schemas.GetProperty(name).GetProperty("enum").EnumerateArray().Select(e => e.GetString()).ShouldBe(values);
    }

    /// <summary>Every field is always there; what a viewer may not see is <c>null</c>, so its type must allow it.</summary>
    [Theory]
    [InlineData("GroupOrderResponse", "inviteUrl reward totals organiserLimitReached noRewardText orderId orderStatus")]
    [InlineData("GroupMember", "joinedVia subtotal qualification items")]
    [InlineData("GroupMemberQualification", "reasonText")]
    [InlineData("GroupReward", "currentTier nextTier")]
    [InlineData("GroupCurrentTier", "noteText")]
    [InlineData("GroupNextTier", "")]
    [InlineData("GroupCampaign", "inviteeRewardText")]
    [InlineData("GroupOrganiser", "")]
    [InlineData("GroupTotals", "")]
    [InlineData("GroupOrderSummary", "")]
    [InlineData("GroupInvitePreview", "inviteeRewardText")]
    [InlineData("ActiveCampaign", "bannerUrl inviteeRewardText")]
    [InlineData("ActiveCampaignTier", "")]
    public void Nullable_AreExactlyTheseFields(string schema, string nullable)
    {
        var properties = Schemas.GetProperty(schema).GetProperty("properties").EnumerateObject().ToList();

        properties.Where(p => p.Value.GetRawText().Contains("\"null\"", StringComparison.Ordinal)).Select(p => p.Name).ShouldBe(nullable.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        Schemas.GetProperty(schema).GetProperty("required").EnumerateArray().Select(r => r.GetString()).ShouldBe(properties.Select(p => p.Name), ignoreOrder: true);
    }

    /// <summary>The order status has one type for the clients, not a second one with the same values.</summary>
    [Fact]
    public void OrderStatus_IsThatOfTheOrders()
    {
        Compact(Property("GroupOrderResponse", "orderStatus")).ShouldBe($$"""{"oneOf":[{"type":"null"},{{Reference("OrderStatus")}}]}""");
        Document.Value.GetRawText().ShouldNotContain("OrderStatusKind");
        Operation("get", Root + "/mine").GetProperty("parameters").EnumerateArray().Select(p => p.GetProperty("name").GetString()).ShouldBe(["status", "page", "pageSize"]);
        Compact(Operation("get", Root + "/mine").GetProperty("parameters")[0].GetProperty("schema")).ShouldBe(Reference("GroupOrderStatus"));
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
