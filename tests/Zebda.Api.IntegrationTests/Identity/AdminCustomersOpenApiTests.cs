using System.Text.Json;
using Zebda.Api.IntegrationTests.Infrastructure;

namespace Zebda.Api.IntegrationTests.Identity;

/// <summary>
/// P4 Part B (B6) AC 11: the committed OpenAPI document has the seven customers admin operations (two from P5 A4a) (tag
/// <c>AdminCustomers</c>), the <c>CustomerStatus</c> and <c>SignupChannel</c> enums and the 06 §3.4 schemas.
/// </summary>
public class AdminCustomersOpenApiTests
{
    private static readonly Lazy<JsonElement> Document = new(() =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(RepositoryRoot(), "src", "Zebda.ApiClient", "openapi", "v1.json"))).RootElement.Clone());

    private static JsonElement Schemas => Document.Value.GetProperty("components").GetProperty("schemas");

    private static JsonElement Operation(string method, string path) => Document.Value.GetProperty("paths").GetProperty(path).GetProperty(method);

    public static TheoryData<string, string, string, string[]> Operations => new()
    {
        { "get", "/api/v1/admin/customers", "AdminListCustomers", ["200", "400", "401", "403"] },
        { "get", "/api/v1/admin/customers/{id}", "AdminGetCustomer", ["200", "401", "403", "404"] },
        { "get", "/api/v1/admin/customers/{id}/orders", "AdminListCustomerOrders", ["200", "400", "401", "403", "404"] },
        { "post", "/api/v1/admin/customers/{id}/block", "AdminBlockCustomer", ["204", "400", "401", "403", "404", "409"] },
        { "post", "/api/v1/admin/customers/{id}/unblock", "AdminUnblockCustomer", ["204", "401", "403", "404", "409"] },
        { "get", "/api/v1/admin/customers/{id}/rewards/ledger", "AdminGetCustomerRewards", ["200", "400", "401", "403", "404"] },
        { "post", "/api/v1/admin/customers/{id}/rewards/adjustments", "AdminAdjustCustomerRewards", ["201", "400", "401", "403", "404", "409", "422"] },
    };

    [Theory]
    [MemberData(nameof(Operations))]
    public void Operation_HasOperationIdTagSummaryAdminSecurityAndResponses(string method, string path, string operationId, string[] responses)
    {
        var operation = Operation(method, path);

        operation.GetProperty("operationId").GetString().ShouldBe(operationId);
        operation.GetProperty("tags").EnumerateArray().Select(t => t.GetString()).ShouldBe(["AdminCustomers"]);
        ProblemAssertions.IsArabic(operation.GetProperty("summary").GetString()).ShouldBeTrue();
        operation.GetProperty("security").EnumerateArray().Single().EnumerateObject().Single().Name.ShouldBe("Admin");
        operation.GetProperty("responses").EnumerateObject().Select(r => r.Name).ShouldBe(responses, ignoreOrder: true);
    }

    [Theory]
    [InlineData("CustomerStatus", new[] { "Active", "Blocked", "PendingDeletion", "Deleted" })]
    [InlineData("SignupChannel", new[] { "App", "Web" })]
    public void Enums_AreStrings(string schema, string[] values)
    {
        Schemas.GetProperty(schema).GetProperty("type").GetString().ShouldBe("string");
        Schemas.GetProperty(schema).GetProperty("enum").EnumerateArray().Select(e => e.GetString()).ShouldBe(values);
    }

    [Fact]
    public void ListStatusParameter_IsTheCustomerStatusEnum_AndResponsesUseThe06Schemas()
    {
        var status = Operation("get", "/api/v1/admin/customers").GetProperty("parameters").EnumerateArray().Single(p => p.GetProperty("name").GetString() == "status");
        status.GetProperty("schema").GetRawText().ShouldContain("#/components/schemas/CustomerStatus");
        Operation("get", "/api/v1/admin/customers").GetProperty("responses").GetProperty("200").GetRawText()
            .ShouldContain("#/components/schemas/PagedResponseOfAdminCustomerListItem");
        Operation("get", "/api/v1/admin/customers/{id}").GetProperty("responses").GetProperty("200").GetRawText()
            .ShouldContain("#/components/schemas/AdminCustomerDetails");
        Operation("get", "/api/v1/admin/customers/{id}/orders").GetProperty("responses").GetProperty("200").GetRawText()
            .ShouldContain("#/components/schemas/PagedResponseOfAdminOrderListItem");
    }

    [Fact]
    public void Schemas_HaveTheMembersAndNullableFlagsOf06()
    {
        Properties("AdminCustomerListItem").ShouldBe(["id", "fullName", "phone", "status", "ordersCount", "totalSpent", "lastOrderAt", "createdAt"], ignoreOrder: true);
        Nullable("AdminCustomerListItem", "fullName").ShouldBeTrue();
        Nullable("AdminCustomerListItem", "lastOrderAt").ShouldBeTrue();
        Nullable("AdminCustomerListItem", "phone").ShouldBeFalse();
        Schemas.GetProperty("AdminCustomerListItem").GetProperty("properties").GetProperty("totalSpent").GetProperty("format").GetString().ShouldBe("int64");

        Properties("AdminCustomerDetails").ShouldBe(
            ["id", "fullName", "phone", "email", "status", "blockedReason", "signupChannel", "createdAt", "deletionRequestedAt", "firstDeliveredOrderAt", "addresses", "stats", "devices"],
            ignoreOrder: true);
        foreach (var property in new[] { "fullName", "email", "blockedReason", "deletionRequestedAt", "firstDeliveredOrderAt" })
        {
            Nullable("AdminCustomerDetails", property).ShouldBeTrue(property);
        }

        Schemas.GetProperty("AdminCustomerDetails").GetProperty("properties").GetProperty("signupChannel").GetRawText().ShouldContain("#/components/schemas/SignupChannel");
        Schemas.GetProperty("AdminCustomerDetails").GetProperty("properties").GetProperty("status").GetRawText().ShouldContain("#/components/schemas/CustomerStatus");
        Properties("AdminCustomerStats").ShouldBe(["ordersCount", "deliveredOrdersCount", "totalSpent", "lastOrderAt"], ignoreOrder: true);
        Properties("AdminCustomerDevices").ShouldBe(["count", "platforms"], ignoreOrder: true);
        Schemas.GetProperty("AdminCustomerDevices").GetProperty("properties").GetProperty("platforms").GetRawText().ShouldContain("#/components/schemas/DevicePlatform");

        var address = Properties("AdminCustomerAddress");
        address.ShouldNotContain("createdAt");
        address.ShouldNotContain("updatedAt");
        foreach (var property in new[] { "street", "building", "floor", "apartment", "landmark", "latitude", "longitude" })
        {
            Nullable("AdminCustomerAddress", property).ShouldBeTrue(property);
        }

        foreach (var property in new[] { "label", "governorate", "cityArea" })
        {
            Nullable("AdminCustomerAddress", property).ShouldBeFalse(property);
        }
    }

    [Fact]
    public void BlockReason_IsARequiredNonNullString_Of1To200()
    {
        var schema = Schemas.GetProperty("AdminBlockCustomerRequest");
        schema.GetProperty("required").EnumerateArray().Select(r => r.GetString()).ShouldBe(["reason"]);
        var reason = schema.GetProperty("properties").GetProperty("reason");
        reason.GetProperty("type").GetString().ShouldBe("string");
        reason.GetProperty("minLength").GetInt32().ShouldBe(1);
        reason.GetProperty("maxLength").GetInt32().ShouldBe(200);
    }

    /// <summary>P5 A4a: 06 §3.4 rewards.</summary>
    [Fact]
    public void Rewards_HaveTheMembersAndNullableFlagsOf06()
    {
        Properties("AdminCustomerRewardsResponse").ShouldBe(["available", "pending", "defaultExpiryDays", "entries"], ignoreOrder: true);
        string[] nullable = ["remaining", "reason", "orderId", "orderNumber", "adminFullName", "expiresAt"];
        var item = Properties("AdminRewardLedgerItem");
        item.ShouldBe(["id", "type", "state", "amount", "label", "createdAt", .. nullable], ignoreOrder: true);
        item.Where(p => Nullable("AdminRewardLedgerItem", p)).ShouldBe(nullable, ignoreOrder: true);

        var request = Schemas.GetProperty("AdjustRewardsRequest");
        request.GetProperty("required").EnumerateArray().Select(r => r.GetString()).ShouldBe(["amount", "reason"], ignoreOrder: true);
        var reason = request.GetProperty("properties").GetProperty("reason");
        (reason.GetProperty("type").GetString(), reason.GetProperty("minLength").GetInt32(), reason.GetProperty("maxLength").GetInt32()).ShouldBe(("string", 3, 200));

        var key = Operation("post", "/api/v1/admin/customers/{id}/rewards/adjustments").GetProperty("parameters").EnumerateArray()
            .Single(p => p.GetProperty("name").GetString() == "Idempotency-Key");
        key.GetProperty("required").GetBoolean().ShouldBeTrue();
    }

    private static List<string> Properties(string schema) =>
        Schemas.GetProperty(schema).GetProperty("properties").EnumerateObject().Select(p => p.Name).ToList();

    private static bool Nullable(string schema, string property) =>
        Schemas.GetProperty(schema).GetProperty("properties").GetProperty(property).GetRawText().Contains("\"null\"", StringComparison.Ordinal);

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
