using System.Text.Json;
using Zebda.Api.IntegrationTests.Infrastructure;

namespace Zebda.Api.IntegrationTests.Rewards;

/// <summary>P5 A3b AC 8 and 11: the committed OpenAPI document has the two rewards operations and the 06 §2.2 schemas.</summary>
public class RewardsOpenApiTests
{
    private static readonly Lazy<JsonElement> Document = new(() =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(RepositoryRoot(), "src", "Zebda.ApiClient", "openapi", "v1.json"))).RootElement.Clone());

    private static JsonElement Schemas => Document.Value.GetProperty("components").GetProperty("schemas");

    [Theory]
    [InlineData("/api/v1/me/rewards", "GetMyRewards", "MyRewardsResponse", new[] { "200", "401", "403", "429" })]
    [InlineData("/api/v1/me/rewards/ledger", "ListMyRewardLedger", "PagedResponseOfRewardLedgerItem", new[] { "200", "400", "401", "403", "429" })]
    public void Operation_IsDocumented(string path, string operationId, string schema, string[] statuses)
    {
        var operation = Document.Value.GetProperty("paths").GetProperty(path).GetProperty("get");

        operation.GetProperty("operationId").GetString().ShouldBe(operationId);
        operation.GetProperty("tags").EnumerateArray().Select(t => t.GetString()).ShouldBe(["Rewards"]);
        ProblemAssertions.IsArabic(operation.GetProperty("summary").GetString()).ShouldBeTrue();
        operation.GetProperty("security").EnumerateArray().Single().EnumerateObject().Single().Name.ShouldBe("Customer");
        operation.GetProperty("responses").EnumerateObject().Select(r => r.Name).ShouldBe(statuses, ignoreOrder: true);
        operation.GetProperty("responses").GetProperty("200").GetRawText().ShouldContain($"#/components/schemas/{schema}\"");
    }

    [Theory]
    [InlineData("MeRewards", new[] { "available", "pending" }, new string[0])]
    [InlineData("MyRewardsResponse", new[] { "available", "pending", "expiringSoon" }, new string[0])]
    [InlineData("ExpiringCredit", new[] { "amount", "expiresAt" }, new string[0])]
    [InlineData("RewardLedgerItem", new[] { "id", "type", "state", "amount", "label", "orderNumber", "expiresAt", "createdAt" }, new[] { "orderNumber", "expiresAt" })]
    public void Schema_HasTheDocumentedProperties(string name, string[] properties, string[] nullable)
    {
        var schema = Schemas.GetProperty(name);

        schema.GetProperty("properties").EnumerateObject().Select(p => p.Name).ShouldBe(properties, ignoreOrder: true);
        schema.GetProperty("required").EnumerateArray().Select(r => r.GetString()).ShouldBe(properties, ignoreOrder: true);
        schema.GetProperty("properties").EnumerateObject().Where(p => p.Value.GetRawText().Contains("\"null\"", StringComparison.Ordinal)).Select(p => p.Name)
            .ShouldBe(nullable, ignoreOrder: true);
    }

    [Theory]
    [InlineData("RewardEntryType", new[] { "Earned", "Spent", "SpendReversed", "Reversed", "Expired", "Adjustment" })]
    [InlineData("RewardEntryState", new[] { "Pending", "Available" })]
    public void Enums_AreStrings(string name, string[] values)
    {
        Schemas.GetProperty(name).GetProperty("type").GetString().ShouldBe("string");
        Schemas.GetProperty(name).GetProperty("enum").EnumerateArray().Select(e => e.GetString()).ShouldBe(values);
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
