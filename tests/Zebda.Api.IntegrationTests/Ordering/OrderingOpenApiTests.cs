using System.Text.Json;
using Zebda.Api.IntegrationTests.Infrastructure;

namespace Zebda.Api.IntegrationTests.Ordering;

/// <summary>P4 AC 20: the committed OpenAPI document contains the 10 Part A operations, their enums and the <c>CheckoutProblem</c> schema.</summary>
public class OrderingOpenApiTests
{
    public static TheoryData<string, string, string, string, string> Operations => new()
    {
        { "post", "/api/v1/orders", "Orders", "PlaceOrder", "Customer" },
        { "get", "/api/v1/orders", "Orders", "ListOrders", "Customer" },
        { "get", "/api/v1/orders/{id}", "Orders", "GetOrder", "Customer" },
        { "post", "/api/v1/orders/{id}/cancel", "Orders", "CancelOrder", "Customer" },
        { "get", "/api/v1/admin/orders", "AdminOrders", "AdminListOrders", "Admin" },
        { "get", "/api/v1/admin/orders/{id}", "AdminOrders", "AdminGetOrder", "Admin" },
        { "post", "/api/v1/admin/orders/{id}/status", "AdminOrders", "AdminChangeOrderStatus", "Admin" },
        { "post", "/api/v1/admin/orders/{id}/cancel", "AdminOrders", "AdminCancelOrder", "Admin" },
        { "post", "/api/v1/admin/orders/{id}/return", "AdminOrders", "AdminReturnOrder", "Admin" },
        { "get", "/api/v1/admin/promo-codes/{id}/redemptions", "AdminPricing", "AdminListPromoCodeRedemptions", "Admin" },
    };

    private static readonly Lazy<JsonElement> Document = new(() =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(RepositoryRoot(), "src", "Zebda.ApiClient", "openapi", "v1.json"))).RootElement.Clone());

    private static JsonElement Schemas => Document.Value.GetProperty("components").GetProperty("schemas");

    private static JsonElement Operation(string method, string path) => Document.Value.GetProperty("paths").GetProperty(path).GetProperty(method);

    [Theory]
    [MemberData(nameof(Operations))]
    public void Operation_HasOperationIdTagSummaryAndSecurity(string method, string path, string tag, string operationId, string scheme)
    {
        var operation = Operation(method, path);

        operation.GetProperty("operationId").GetString().ShouldBe(operationId);
        operation.GetProperty("tags").EnumerateArray().Select(t => t.GetString()).ShouldBe([tag]);
        ProblemAssertions.IsArabic(operation.GetProperty("summary").GetString()).ShouldBeTrue();
        operation.GetProperty("security").EnumerateArray().Single().EnumerateObject().Single().Name.ShouldBe(scheme);
    }

    [Fact]
    public void NoPackingSlipEndpoint() => Document.Value.GetProperty("paths").TryGetProperty("/api/v1/admin/orders/{id}/packing-slip", out _).ShouldBeFalse();

    [Theory]
    [InlineData("OrderStatus", new[] { "Pending", "Confirmed", "Preparing", "OutForDelivery", "Delivered", "Cancelled", "Returned" })]
    [InlineData("OrderDiscountSource", new[] { "Promotion", "PromoCode", "GroupReward", "RewardCredit" })]
    [InlineData("OrderActorType", new[] { "Customer", "Admin", "System" })]
    [InlineData("PromoCodeRedemptionStatus", new[] { "Applied", "Reversed" })]
    public void Enums_AreStrings(string schema, string[] values)
    {
        Schemas.GetProperty(schema).GetProperty("type").GetString().ShouldBe("string");
        Schemas.GetProperty(schema).GetProperty("enum").EnumerateArray().Select(e => e.GetString()).ShouldBe(values);
    }

    [Fact]
    public void PlaceOrder_TakesAnIdempotencyKey_AndDocumentsCheckoutProblems()
    {
        var operation = Operation("post", "/api/v1/orders");

        var key = operation.GetProperty("parameters").EnumerateArray().Single(p => p.GetProperty("name").GetString() == "Idempotency-Key");
        key.GetProperty("required").GetBoolean().ShouldBeTrue();
        key.GetProperty("in").GetString().ShouldBe("header");
        var responses = operation.GetProperty("responses");
        responses.EnumerateObject().Select(r => r.Name).ShouldBe(["201", "400", "401", "403", "409", "422", "429"], ignoreOrder: true);
        foreach (var status in new[] { "409", "422" })
        {
            responses.GetProperty(status).GetRawText().ShouldContain("#/components/schemas/CheckoutProblem");
        }

        var problem = Schemas.GetProperty("CheckoutProblem").GetRawText();
        problem.ShouldContain("#/components/schemas/ProblemDetails");
        problem.ShouldContain("#/components/schemas/Quote");
        Required(Schemas.GetProperty("PlaceOrderRequest")).ShouldBe(["addressId", "expectedTotal"], ignoreOrder: true);
        Nullable("PlaceOrderRequest", "addressId").ShouldBeFalse();
        Nullable("PlaceOrderRequest", "promoCode").ShouldBeTrue();
        Nullable("PlaceOrderRequest", "notes").ShouldBeTrue();
    }

    [Fact]
    public void StatusParameters_AndToStatus_ReferenceTheEnums()
    {
        Parameter("get", "/api/v1/orders", "status").ShouldContain("#/components/schemas/OrderStatus");
        var adminStatus = Parameter("get", "/api/v1/admin/orders", "status");
        adminStatus.ShouldContain("\"array\"");
        adminStatus.ShouldContain("#/components/schemas/OrderStatus");
        Parameter("get", "/api/v1/admin/promo-codes/{id}/redemptions", "status").ShouldContain("#/components/schemas/PromoCodeRedemptionStatus");
        var change = Schemas.GetProperty("AdminChangeOrderStatusRequest");
        change.GetProperty("properties").GetProperty("toStatus").GetRawText().ShouldContain("#/components/schemas/OrderStatus");
        change.GetProperty("properties").TryGetProperty("target", out _).ShouldBeFalse();
        Required(change).ShouldBe(["toStatus"]);
    }

    [Fact]
    public void Schemas_HaveRequiredAndNullableFlagsOf06()
    {
        Nullable("OrderSummary", "imageUrl").ShouldBeTrue();
        foreach (var property in new[] { "promoCode", "notes", "cancellationReason" })
        {
            Nullable("OrderDetails", property).ShouldBeTrue(property);
        }

        Nullable("OrderItemResponse", "unitSalePrice").ShouldBeTrue();
        Nullable("OrderItemResponse", "imageUrl").ShouldBeTrue();
        foreach (var property in new[] { "street", "building", "floor", "apartment", "landmark" })
        {
            Nullable("OrderAddressResponse", property).ShouldBeTrue(property);
        }

        Schemas.GetProperty("OrderAddressResponse").GetProperty("properties").TryGetProperty("latitude", out _).ShouldBeFalse();
        foreach (var property in new[] { "confirmedAt", "deliveredAt", "cancelledAt", "returnedAt", "promoCode", "notes", "cancellationReason" })
        {
            Nullable("AdminOrderDetails", property).ShouldBeTrue(property);
        }

        foreach (var property in new[] { "street", "latitude", "longitude" })
        {
            Nullable("AdminOrderAddress", property).ShouldBeTrue(property);
        }

        Nullable("AdminOrderHistoryEntry", "fromStatus").ShouldBeTrue();
        Nullable("AdminOrderHistoryEntry", "actorName").ShouldBeTrue();
        Nullable("AdminOrderHistoryEntry", "reason").ShouldBeTrue();
        Nullable("PromoCodeRedemptionResponse", "orderNumber").ShouldBeTrue();
        Nullable("PromoCodeRedemptionResponse", "customerName").ShouldBeTrue();
        Nullable("OrderDetails", "total").ShouldBeFalse();
        Schemas.GetProperty("AdminProductListItem").GetProperty("properties").GetProperty("totalStock").GetProperty("format").GetString().ShouldBe("int64");
        foreach (var schema in new[] { "OrderDetails", "AdminOrderDetails", "AdminOrderListItem", "OrderSummary", "PlaceOrderRequest" })
        {
            var properties = Schemas.GetProperty(schema).GetProperty("properties");
            properties.TryGetProperty("paymentMethod", out _).ShouldBeFalse(schema);
            properties.TryGetProperty("paymentStatus", out _).ShouldBeFalse(schema);
        }
    }

    [Theory]
    [InlineData("CancelOrderRequest")]
    [InlineData("AdminOrderReasonRequest")]
    public void CancelAndReturnReason_IsARequiredNonNullString_Of1To300(string schema)
    {
        Required(Schemas.GetProperty(schema)).ShouldBe(["reason"]);
        Nullable(schema, "reason").ShouldBeFalse();
        var reason = Schemas.GetProperty(schema).GetProperty("properties").GetProperty("reason");
        reason.GetProperty("type").GetString().ShouldBe("string");
        reason.GetProperty("minLength").GetInt32().ShouldBe(1);
        reason.GetProperty("maxLength").GetInt32().ShouldBe(300);
    }

    [Fact]
    public void ForwardStepReason_StaysOptional()
    {
        Required(Schemas.GetProperty("AdminChangeOrderStatusRequest")).ShouldBe(["toStatus"]);
        Nullable("AdminChangeOrderStatusRequest", "reason").ShouldBeTrue();
    }

    private static string Parameter(string method, string path, string name) =>
        Operation(method, path).GetProperty("parameters").EnumerateArray().Single(p => p.GetProperty("name").GetString() == name).GetProperty("schema").GetRawText();

    private static List<string> Required(JsonElement schema) =>
        schema.TryGetProperty("required", out var required) ? required.EnumerateArray().Select(r => r.GetString()!).ToList() : [];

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
