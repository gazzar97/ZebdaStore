using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Zebda.Domain.Catalog;
using Zebda.Domain.Common;
using Zebda.Infrastructure.Persistence;

namespace Zebda.ArchitectureTests;

/// <summary>P2 AC 23: catalogue persistence and dependency rules.</summary>
public class CatalogRulesTests
{
    private static IModel Model()
    {
        var options = new DbContextOptionsBuilder<ZebdaDbContext>();
        ZebdaDbContext.ConfigureNpgsql(options, "Host=localhost;Database=model_only");
        using var context = new ZebdaDbContext(options.Options);
        return context.Model;
    }

    [Fact]
    public void CatalogAuditableEntities_AreTheDocumentedOnes()
    {
        var catalog = Model().GetEntityTypes().Where(e => e.GetSchema() == "catalog").ToList();

        catalog.Where(e => typeof(IAuditable).IsAssignableFrom(e.ClrType)).Select(e => e.ClrType.Name)
            .ShouldBe(["Category", "Product", "ProductVariant", "ProductImage", "CatalogImage"], ignoreOrder: true);
        catalog.Where(e => !typeof(IAuditable).IsAssignableFrom(e.ClrType)).Select(e => e.ClrType.Name)
            .ShouldBe(["CatalogImageRendition", "StockMovement"], ignoreOrder: true);
    }

    [Fact]
    public void StockQty_IsNeverWrittenThroughATrackedEntity()
    {
        var setter = typeof(ProductVariant).GetProperty(nameof(ProductVariant.StockQty))!.SetMethod!;
        setter.IsPrivate.ShouldBeTrue();

        var property = Model().FindEntityType(typeof(ProductVariant))!.FindProperty(nameof(ProductVariant.StockQty))!;
        property.GetAfterSaveBehavior().ShouldBe(PropertySaveBehavior.Ignore);

        // No domain method assigns the stock: only the private setter used by EF materialisation exists.
        typeof(ProductVariant).GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Where(m => m.Name.Contains("StockQty", StringComparison.Ordinal) && m != setter && m.Name != "get_StockQty")
            .ShouldBeEmpty();
    }

    [Fact]
    public void VariantVersion_IsTheConcurrencyToken()
    {
        var variant = Model().FindEntityType(typeof(ProductVariant))!;

        variant.FindProperty(nameof(ProductVariant.Version))!.IsConcurrencyToken.ShouldBeTrue();
        variant.FindProperty("xmin").ShouldBeNull();
        Model().FindEntityType(typeof(Category))!.FindProperty("xmin")!.IsConcurrencyToken.ShouldBeTrue();
        Model().FindEntityType(typeof(Product))!.FindProperty("xmin")!.IsConcurrencyToken.ShouldBeTrue();
    }

    [Fact]
    public void DomainAndApplication_DoNotReferenceSkiaSharp()
    {
        foreach (var assembly in new[] { Assemblies.Domain, Assemblies.Application })
        {
            assembly.GetReferencedAssemblies().Select(a => a.Name).ShouldNotContain("SkiaSharp");
            NetArchTest.Rules.Types.InAssembly(assembly).ShouldNot().HaveDependencyOn("SkiaSharp").GetResult().IsSuccessful.ShouldBeTrue();
        }

        Assemblies.Infrastructure.GetReferencedAssemblies().Select(a => a.Name).ShouldContain("SkiaSharp");
    }

    [Fact]
    public void CatalogForeignKeys_StayInsideTheCatalogSchema()
    {
        var crossing = Model().GetEntityTypes()
            .Where(e => e.GetSchema() == "catalog")
            .SelectMany(e => e.GetForeignKeys())
            .Where(fk => fk.PrincipalEntityType.GetSchema() != "catalog")
            .Select(fk => $"{fk.DeclaringEntityType.ClrType.Name} -> {fk.PrincipalEntityType.ClrType.Name}")
            .ToList();

        crossing.ShouldBeEmpty();
    }
}
