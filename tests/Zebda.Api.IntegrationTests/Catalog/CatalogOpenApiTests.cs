using System.Text.Json;
using Zebda.Api.IntegrationTests.Infrastructure;

namespace Zebda.Api.IntegrationTests.Catalog;

/// <summary>AC 22: the committed OpenAPI document matches the P2 contract.</summary>
public class CatalogOpenApiTests
{
    public static TheoryData<string, string, string, string, string?> Operations => new()
    {
        { "get", "/api/v1/categories", "Catalog", "ListCategories", null },
        { "get", "/api/v1/home", "Catalog", "GetHome", null },
        { "get", "/api/v1/products", "Catalog", "ListProducts", null },
        { "get", "/api/v1/products/{id}", "Catalog", "GetProduct", null },
        { "get", "/api/v1/images/{id}/{size}", "Images", "GetImage", null },
        { "get", "/api/v1/admin/categories", "AdminCatalog", "AdminListCategories", "Admin" },
        { "get", "/api/v1/admin/categories/{id}", "AdminCatalog", "AdminGetCategory", "Admin" },
        { "post", "/api/v1/admin/categories", "AdminCatalog", "AdminCreateCategory", "Admin" },
        { "put", "/api/v1/admin/categories/{id}", "AdminCatalog", "AdminUpdateCategory", "Admin" },
        { "post", "/api/v1/admin/categories/{id}/activate", "AdminCatalog", "AdminActivateCategory", "Admin" },
        { "post", "/api/v1/admin/categories/{id}/deactivate", "AdminCatalog", "AdminDeactivateCategory", "Admin" },
        { "put", "/api/v1/admin/categories/order", "AdminCatalog", "AdminReorderCategories", "Admin" },
        { "get", "/api/v1/admin/products", "AdminCatalog", "AdminListProducts", "Admin" },
        { "get", "/api/v1/admin/products/{id}", "AdminCatalog", "AdminGetProduct", "Admin" },
        { "post", "/api/v1/admin/products", "AdminCatalog", "AdminCreateProduct", "Admin" },
        { "put", "/api/v1/admin/products/{id}", "AdminCatalog", "AdminUpdateProduct", "Admin" },
        { "post", "/api/v1/admin/products/{id}/activate", "AdminCatalog", "AdminActivateProduct", "Admin" },
        { "post", "/api/v1/admin/products/{id}/deactivate", "AdminCatalog", "AdminDeactivateProduct", "Admin" },
        { "put", "/api/v1/admin/products/{id}/images", "AdminCatalog", "AdminSetProductImages", "Admin" },
        { "post", "/api/v1/admin/products/{id}/variants", "AdminCatalog", "AdminCreateVariant", "Admin" },
        { "get", "/api/v1/admin/variants/{id}", "AdminCatalog", "AdminGetVariant", "Admin" },
        { "put", "/api/v1/admin/variants/{id}", "AdminCatalog", "AdminUpdateVariant", "Admin" },
        { "post", "/api/v1/admin/variants/{id}/activate", "AdminCatalog", "AdminActivateVariant", "Admin" },
        { "post", "/api/v1/admin/variants/{id}/deactivate", "AdminCatalog", "AdminDeactivateVariant", "Admin" },
        { "put", "/api/v1/admin/variants/{id}/price", "AdminCatalog", "AdminSetVariantPrice", "Admin" },
        { "post", "/api/v1/admin/variants/{id}/stock-adjustments", "AdminCatalog", "AdminAdjustStock", "Admin" },
        { "get", "/api/v1/admin/variants/{id}/stock-movements", "AdminCatalog", "AdminListStockMovements", "Admin" },
        { "post", "/api/v1/admin/images", "AdminCatalog", "AdminUploadImage", "Admin" },
    };

    private static readonly Lazy<JsonElement> Document = new(() =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(RepositoryRoot(), "src", "Zebda.ApiClient", "openapi", "v1.json"))).RootElement.Clone());

    private static JsonElement Schemas => Document.Value.GetProperty("components").GetProperty("schemas");

    private static JsonElement Operation(string method, string path) => Document.Value.GetProperty("paths").GetProperty(path).GetProperty(method);

    [Fact]
    public void ThereAre28CatalogOperations() => Operations.Count.ShouldBe(28);

    [Theory]
    [MemberData(nameof(Operations))]
    public void Operation_HasOperationIdTagSummaryAndSecurity(string method, string path, string tag, string operationId, string? scheme)
    {
        var operation = Operation(method, path);

        operation.GetProperty("operationId").GetString().ShouldBe(operationId);
        operation.GetProperty("tags").EnumerateArray().Select(t => t.GetString()).ShouldBe([tag]);
        ProblemAssertions.IsArabic(operation.GetProperty("summary").GetString()).ShouldBeTrue();
        if (scheme is null)
        {
            (operation.TryGetProperty("security", out var none) && none.GetArrayLength() > 0).ShouldBeFalse();
        }
        else
        {
            operation.GetProperty("security").EnumerateArray().Single().EnumerateObject().Single().Name.ShouldBe(scheme);
        }
    }

    [Theory]
    [InlineData("StockStatus", new[] { "Available", "LowStock", "OutOfStock" })]
    [InlineData("ProductSort", new[] { "Relevance", "Newest", "PriceAsc", "PriceDesc" })]
    [InlineData("StockMovementReason", new[] { "Restock", "Damaged", "Correction", "Other", "OrderPlaced", "OrderCancelled", "OrderReturned" })]
    public void Enums_AreStrings(string schema, string[] values)
    {
        Schemas.GetProperty(schema).GetProperty("type").GetString().ShouldBe("string");
        Schemas.GetProperty(schema).GetProperty("enum").EnumerateArray().Select(e => e.GetString()).ShouldBe(values);
    }

    [Fact]
    public void ListProducts_SortReferencesTheEnum()
    {
        var sort = Operation("get", "/api/v1/products").GetProperty("parameters").EnumerateArray().Single(p => p.GetProperty("name").GetString() == "sort");

        sort.GetProperty("schema").GetRawText().ShouldContain("#/components/schemas/ProductSort");
    }

    [Fact]
    public void Upload_IsMultipart_AndImageIsWebp()
    {
        var body = Operation("post", "/api/v1/admin/images").GetProperty("requestBody").GetProperty("content").GetProperty("multipart/form-data").GetProperty("schema");
        body.GetProperty("required").EnumerateArray().Select(r => r.GetString()).ShouldBe(["file"]);
        body.GetProperty("properties").GetProperty("file").GetProperty("format").GetString().ShouldBe("binary");

        var ok = Operation("get", "/api/v1/images/{id}/{size}").GetProperty("responses").GetProperty("200").GetProperty("content");
        ok.TryGetProperty("image/webp", out _).ShouldBeTrue();
    }

    [Fact]
    public void StockAdjustment_RequiresAnIdempotencyKeyHeader()
    {
        var header = Operation("post", "/api/v1/admin/variants/{id}/stock-adjustments").GetProperty("parameters").EnumerateArray()
            .Single(p => p.GetProperty("name").GetString() == "Idempotency-Key");

        header.GetProperty("in").GetString().ShouldBe("header");
        header.GetProperty("required").GetBoolean().ShouldBeTrue();
    }

    [Theory]
    [InlineData("/api/v1/admin/categories/{id}")]
    [InlineData("/api/v1/admin/products/{id}")]
    [InlineData("/api/v1/admin/variants/{id}")]
    public void VersionedResources_DocumentETagAndRequiredIfMatch(string path)
    {
        var item = Document.Value.GetProperty("paths").GetProperty(path);

        item.GetProperty("get").GetProperty("responses").GetProperty("200").GetProperty("headers").TryGetProperty("ETag", out _).ShouldBeTrue();
        var ifMatch = item.GetProperty("put").GetProperty("parameters").EnumerateArray().Single(p => p.GetProperty("name").GetString() == "If-Match");
        ifMatch.GetProperty("in").GetString().ShouldBe("header");
        ifMatch.GetProperty("required").GetBoolean().ShouldBeTrue();
    }

    [Fact]
    public void Schemas_HaveRequiredAndNullableFlagsOfTheExamples()
    {
        Required("ProductCard").ShouldBe(["id", "name", "imageUrl", "fromPrice", "fromSalePrice", "hasMultipleVariants", "availability", "promotionBadges"], ignoreOrder: true);
        Nullable("ProductCard", "imageUrl").ShouldBeTrue();
        Nullable("ProductCard", "fromSalePrice").ShouldBeTrue();
        Nullable("ProductCard", "fromPrice").ShouldBeFalse();
        Nullable("ProductVariantResponse", "salePrice").ShouldBeTrue();
        Nullable("ProductVariantResponse", "saleEndsAt").ShouldBeTrue();
        Nullable("ProductVariantResponse", "maxPerOrder").ShouldBeTrue();
        Nullable("CategoryResponse", "parentId").ShouldBeTrue();
        Nullable("CategoryResponse", "imageUrl").ShouldBeTrue();
        Required("HomeResponse").ShouldBe(["categories", "onSale", "newest", "campaigns"], ignoreOrder: true);
        Required("ProductDetails").ShouldContain("promotionBadges");
        Required("CategoryRequest").ShouldBe(["name"]);
        Required("ProductRequest").ShouldBe(["name", "categoryId"], ignoreOrder: true);
        Required("CreateVariantRequest").ShouldBe(["name", "sku", "price"], ignoreOrder: true);
        Required("StockAdjustmentRequest").ShouldBe(["delta", "reason"], ignoreOrder: true);
        Nullable("AdminProductListItem", "stockStatus").ShouldBeTrue();
        Nullable("AdminProductListItem", "minPrice").ShouldBeTrue();
        Required("UploadImageResponse").ShouldBe(["imageId", "width", "height", "thumbUrl", "mediumUrl", "largeUrl"], ignoreOrder: true);
    }

    private static List<string> Required(string schema) =>
        Schemas.GetProperty(schema).TryGetProperty("required", out var required) ? required.EnumerateArray().Select(r => r.GetString()!).ToList() : [];

    private static bool Nullable(string schema, string property)
    {
        var definition = Schemas.GetProperty(schema).GetProperty("properties").GetProperty(property);
        var text = definition.GetRawText();
        return text.Contains("\"null\"", StringComparison.Ordinal) || (definition.TryGetProperty("nullable", out var n) && n.GetBoolean());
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
