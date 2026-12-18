using System.Text.Json;
using Zebda.Api.IntegrationTests.Infrastructure;

namespace Zebda.Api.IntegrationTests.Notifications;

/// <summary>
/// P4 Part B AC 11 (B4 part): the committed OpenAPI document has the two customer notification operations, the
/// <c>NotificationType</c> enum and the 06 §2.2 schemas.
/// </summary>
public class NotificationsOpenApiTests
{
    private static readonly Lazy<JsonElement> Document = new(() =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(RepositoryRoot(), "src", "Zebda.ApiClient", "openapi", "v1.json"))).RootElement.Clone());

    private static JsonElement Schemas => Document.Value.GetProperty("components").GetProperty("schemas");

    private static JsonElement Operation(string method, string path) => Document.Value.GetProperty("paths").GetProperty(path).GetProperty(method);

    [Theory]
    [InlineData("get", "/api/v1/me/notifications", "ListNotifications", "200")]
    [InlineData("post", "/api/v1/me/notifications/read", "MarkNotificationsRead", "204")]
    public void Operation_HasOperationIdTagSummaryAndCustomerSecurity(string method, string path, string operationId, string success)
    {
        var operation = Operation(method, path);

        operation.GetProperty("operationId").GetString().ShouldBe(operationId);
        operation.GetProperty("tags").EnumerateArray().Select(t => t.GetString()).ShouldBe(["Notifications"]);
        ProblemAssertions.IsArabic(operation.GetProperty("summary").GetString()).ShouldBeTrue();
        operation.GetProperty("security").EnumerateArray().Single().EnumerateObject().Single().Name.ShouldBe("Customer");
        var responses = operation.GetProperty("responses").EnumerateObject().Select(r => r.Name).ToList();
        responses.ShouldContain(success);
        responses.ShouldContain("401");
        responses.ShouldContain("403");
    }

    [Fact]
    public void ListNotifications_Returns_NotificationsResponse()
    {
        Operation("get", "/api/v1/me/notifications").GetProperty("responses").GetProperty("200").GetRawText()
            .ShouldContain("#/components/schemas/NotificationsResponse");

        var response = Schemas.GetProperty("NotificationsResponse");
        Required(response).ShouldBe(["items", "unreadCount"], ignoreOrder: true);
        response.GetProperty("properties").GetProperty("items").GetRawText().ShouldContain("#/components/schemas/NotificationItem");

        var item = Schemas.GetProperty("NotificationItem");
        var properties = new[] { "id", "type", "title", "body", "deepLink", "isRead", "createdAt" };
        item.GetProperty("properties").EnumerateObject().Select(p => p.Name).ShouldBe(properties, ignoreOrder: true);
        Required(item).ShouldBe(properties, ignoreOrder: true);
        item.GetProperty("properties").GetProperty("type").GetRawText().ShouldContain("#/components/schemas/NotificationType");
        foreach (var property in properties.Where(p => p != "type"))
        {
            item.GetProperty("properties").GetProperty(property).GetRawText().ShouldNotContain("\"null\"", Case.Sensitive, property);
        }
    }

    [Fact]
    public void NotificationType_IsAStringEnum_WithOrderStatus()
    {
        Schemas.GetProperty("NotificationType").GetProperty("type").GetString().ShouldBe("string");
        Schemas.GetProperty("NotificationType").GetProperty("enum").EnumerateArray().Select(e => e.GetString()).ShouldBe(["OrderStatus"]);
    }

    [Fact]
    public void MarkNotificationsRead_TakesOptionalIdsOf1To50_AndOptionalAll()
    {
        Operation("post", "/api/v1/me/notifications/read").GetProperty("requestBody").GetRawText()
            .ShouldContain("#/components/schemas/MarkNotificationsReadRequest");
        Operation("post", "/api/v1/me/notifications/read").GetProperty("responses").TryGetProperty("200", out _).ShouldBeFalse();

        var request = Schemas.GetProperty("MarkNotificationsReadRequest");
        Required(request).ShouldBeEmpty();
        var ids = request.GetProperty("properties").GetProperty("ids");
        ids.GetProperty("minItems").GetInt32().ShouldBe(1);
        ids.GetProperty("maxItems").GetInt32().ShouldBe(50);
        ids.GetProperty("items").GetProperty("format").GetString().ShouldBe("uuid");
        request.GetProperty("properties").GetProperty("all").GetRawText().ShouldContain("boolean");
    }

    private static List<string> Required(JsonElement schema) =>
        schema.TryGetProperty("required", out var required) ? required.EnumerateArray().Select(r => r.GetString()!).ToList() : [];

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
