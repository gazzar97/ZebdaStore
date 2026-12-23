using System.Text.Json;
using Zebda.Api.IntegrationTests.Infrastructure;

namespace Zebda.Api.IntegrationTests.Pricing;

/// <summary>P3 AC 19: the committed OpenAPI document contains the 23 cart/pricing/settings operations of the Task Spec and the rewards setting of P5 A4a.</summary>
public class PricingOpenApiTests
{
    public static TheoryData<string, string, string, string, string> Operations => new()
    {
        { "get", "/api/v1/cart", "Cart", "GetCart", "Customer" },
        { "post", "/api/v1/cart/quote", "Cart", "QuoteCart", "Customer" },
        { "put", "/api/v1/cart/items/{variantId}", "Cart", "SetCartItem", "Customer" },
        { "delete", "/api/v1/cart/items/{variantId}", "Cart", "RemoveCartItem", "Customer" },
        { "delete", "/api/v1/cart", "Cart", "ClearCart", "Customer" },
        { "get", "/api/v1/admin/promotions", "AdminPricing", "AdminListPromotions", "Admin" },
        { "get", "/api/v1/admin/promotions/{id}", "AdminPricing", "AdminGetPromotion", "Admin" },
        { "post", "/api/v1/admin/promotions", "AdminPricing", "AdminCreatePromotion", "Admin" },
        { "put", "/api/v1/admin/promotions/{id}", "AdminPricing", "AdminUpdatePromotion", "Admin" },
        { "post", "/api/v1/admin/promotions/{id}/activate", "AdminPricing", "AdminActivatePromotion", "Admin" },
        { "post", "/api/v1/admin/promotions/{id}/pause", "AdminPricing", "AdminPausePromotion", "Admin" },
        { "post", "/api/v1/admin/promotions/{id}/end", "AdminPricing", "AdminEndPromotion", "Admin" },
        { "get", "/api/v1/admin/promo-codes", "AdminPricing", "AdminListPromoCodes", "Admin" },
        { "get", "/api/v1/admin/promo-codes/{id}", "AdminPricing", "AdminGetPromoCode", "Admin" },
        { "post", "/api/v1/admin/promo-codes", "AdminPricing", "AdminCreatePromoCode", "Admin" },
        { "put", "/api/v1/admin/promo-codes/{id}", "AdminPricing", "AdminUpdatePromoCode", "Admin" },
        { "post", "/api/v1/admin/promo-codes/{id}/activate", "AdminPricing", "AdminActivatePromoCode", "Admin" },
        { "post", "/api/v1/admin/promo-codes/{id}/pause", "AdminPricing", "AdminPausePromoCode", "Admin" },
        { "post", "/api/v1/admin/promo-codes/{id}/end", "AdminPricing", "AdminEndPromoCode", "Admin" },
        { "get", "/api/v1/admin/settings", "AdminSettings", "AdminGetSettings", "Admin" },
        { "put", "/api/v1/admin/settings/delivery", "AdminSettings", "AdminUpdateDeliverySettings", "Admin" },
        { "put", "/api/v1/admin/settings/discount-cap", "AdminSettings", "AdminUpdateDiscountCapSettings", "Admin" },
        { "put", "/api/v1/admin/settings/otp", "AdminSettings", "AdminUpdateOtpSettings", "Admin" },
        { "put", "/api/v1/admin/settings/rewards", "AdminSettings", "AdminUpdateRewardsSettings", "Admin" },
    };

    private static readonly Lazy<JsonElement> Document = new(() =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(RepositoryRoot(), "src", "Zebda.ApiClient", "openapi", "v1.json"))).RootElement.Clone());

    private static JsonElement Schemas => Document.Value.GetProperty("components").GetProperty("schemas");

    private static JsonElement Operation(string method, string path) => Document.Value.GetProperty("paths").GetProperty(path).GetProperty(method);

    [Fact]
    public void ThereAre24Operations() => Operations.Count.ShouldBe(24);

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

    [Theory]
    [InlineData("LineAvailability", new[] { "Available", "LowStock", "InsufficientStock", "OutOfStock", "Unavailable" })]
    [InlineData("DiscountSource", new[] { "Promotion", "PromoCode", "GroupReward" })]
    [InlineData("QuotePromoCodeStatus", new[] { "Applied", "Invalid", "NotApplicable", "LimitReached", "NotCombinable" })]
    [InlineData("PromotionScope", new[] { "Cart", "Category", "Product" })]
    [InlineData("DiscountType", new[] { "Percent", "Fixed" })]
    [InlineData("MarketingStatus", new[] { "Draft", "Active", "Paused", "Ended" })]
    public void Enums_AreStrings(string schema, string[] values)
    {
        Schemas.GetProperty(schema).GetProperty("type").GetString().ShouldBe("string");
        Schemas.GetProperty(schema).GetProperty("enum").EnumerateArray().Select(e => e.GetString()).ShouldBe(values, ignoreOrder: true);
    }

    [Theory]
    [InlineData("/api/v1/admin/promotions/{id}")]
    [InlineData("/api/v1/admin/promo-codes/{id}")]
    [InlineData("/api/v1/admin/settings/delivery")]
    [InlineData("/api/v1/admin/settings/discount-cap")]
    [InlineData("/api/v1/admin/settings/otp")]
    [InlineData("/api/v1/admin/settings/rewards")]
    public void VersionedResources_RequireIfMatch_AndReturnAnETag(string path)
    {
        var put = Operation("put", path);

        var ifMatch = put.GetProperty("parameters").EnumerateArray().Single(p => p.GetProperty("name").GetString() == "If-Match");
        ifMatch.GetProperty("required").GetBoolean().ShouldBeTrue();
        put.GetProperty("responses").GetProperty("200").GetProperty("headers").TryGetProperty("ETag", out _).ShouldBeTrue();
    }

    [Fact]
    public void StatusFilters_ReferenceMarketingStatus()
    {
        foreach (var path in new[] { "/api/v1/admin/promotions", "/api/v1/admin/promo-codes" })
        {
            var status = Operation("get", path).GetProperty("parameters").EnumerateArray().Single(p => p.GetProperty("name").GetString() == "status");
            status.GetProperty("schema").GetRawText().ShouldContain("#/components/schemas/MarketingStatus");
        }
    }

    [Fact]
    public void Schemas_HaveRequiredAndNullableFlagsOf06()
    {
        var quote = Schemas.GetProperty("Quote");
        Required(quote).ShouldBe(
            ["lines", "subtotal", "discounts", "discountTotal", "creditApplied", "creditAvailable", "deliveryFee", "freeDeliveryThreshold", "freeDeliveryRemaining", "total", "minimumOrder", "meetsMinimumOrder", "canCheckout", "promoCode"],
            ignoreOrder: true);
        Nullable("Quote", "promoCode").ShouldBeTrue();
        foreach (var forbidden in new[] { "addedBy", "reward", "pendingRewards", "issues" })
        {
            quote.GetProperty("properties").TryGetProperty(forbidden, out _).ShouldBeFalse(forbidden);
        }

        Schemas.GetProperty("QuoteLine").GetProperty("properties").TryGetProperty("availableQuantity", out _).ShouldBeFalse();
        foreach (var property in new[] { "imageUrl", "unitSalePrice", "maxPerOrder", "issue" })
        {
            Nullable("QuoteLine", property).ShouldBeTrue(property);
        }

        Nullable("QuoteLine", "lineSubtotal").ShouldBeFalse();
        Nullable("QuoteDiscount", "sourceId").ShouldBeTrue();
        Nullable("PromotionTarget", "name").ShouldBeTrue();
        foreach (var property in new[] { "minSubtotal", "maxDiscount", "endsAt", "updatedAt" })
        {
            Nullable("PromotionResponse", property).ShouldBeTrue(property);
        }

        Nullable("PromoCodeResponse", "usageLimitTotal").ShouldBeTrue();
        Nullable("PromoCodeRequest", "code").ShouldBeTrue();
        Required(Schemas.GetProperty("SetCartItemRequest")).ShouldBe(["quantity"]);
        Operation("put", "/api/v1/cart/items/{variantId}").GetProperty("requestBody").GetProperty("required").GetBoolean().ShouldBeTrue();
    }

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
