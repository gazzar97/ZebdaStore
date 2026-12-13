using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Zebda.Infrastructure.Catalog.Seeding;

/// <summary>The embedded <c>catalog-demo.json</c> (D-042). Prices in piastres; sale days relative to the seed time.</summary>
internal sealed record CatalogDemoData(
    [property: JsonPropertyName("categories")] IReadOnlyList<DemoCategory> Categories,
    [property: JsonPropertyName("products")] IReadOnlyList<DemoProduct> Products)
{
    public const string ResourceName = "Zebda.Infrastructure.Catalog.Seeding.catalog-demo.json";

    public static CatalogDemoData Load()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Embedded resource {ResourceName} is missing.");
        return JsonSerializer.Deserialize<CatalogDemoData>(stream)
            ?? throw new InvalidOperationException($"Embedded resource {ResourceName} is empty.");
    }
}

internal sealed record DemoCategory(
    [property: JsonPropertyName("key")] string Key,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("slug")] string? Slug,
    [property: JsonPropertyName("hue")] float? Hue,
    [property: JsonPropertyName("inactive")] bool Inactive,
    [property: JsonPropertyName("children")] IReadOnlyList<DemoCategory>? Children);

internal sealed record DemoProduct(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("cat")] string Category,
    [property: JsonPropertyName("desc")] string? Description,
    [property: JsonPropertyName("images")] int? Images,
    [property: JsonPropertyName("inactive")] bool Inactive,
    [property: JsonPropertyName("variants")] IReadOnlyList<DemoVariant> Variants);

/// <summary><c>s</c> = sale price, <c>sd</c>/<c>ed</c> = sale start/end in days from now, <c>q</c> = stock, <c>off</c> = inactive.</summary>
internal sealed record DemoVariant(
    [property: JsonPropertyName("n")] string Name,
    [property: JsonPropertyName("sku")] string Sku,
    [property: JsonPropertyName("p")] long Price,
    [property: JsonPropertyName("s")] long? SalePrice,
    [property: JsonPropertyName("sd")] int? SaleStartsInDays,
    [property: JsonPropertyName("ed")] int? SaleEndsInDays,
    [property: JsonPropertyName("q")] int Stock,
    [property: JsonPropertyName("max")] int? MaxPerOrder,
    [property: JsonPropertyName("off")] bool Inactive);
