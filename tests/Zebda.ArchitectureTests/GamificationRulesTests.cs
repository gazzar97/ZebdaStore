using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using NetArchTest.Rules;
using Zebda.Domain.Common;
using Zebda.Domain.Gamification.Campaigns;
using Zebda.Domain.Gamification.Groups;
using Zebda.Infrastructure.Persistence;

namespace Zebda.ArchitectureTests;

/// <summary>P5 B1, B3a, B3b: what the Gamification module may use, and its schema.</summary>
public partial class GamificationRulesTests
{
    /// <summary>Products, images and settings; for groups also the cart, the customer, what they ordered and the price. The endpoint: the permission names.</summary>
    [Theory]
    [InlineData(@"^Zebda\.(Domain|Application|Infrastructure)\.Gamification(\.|$)", new[]
    {
        "Zebda.Application.Catalog.Contracts", "Zebda.Application.Platform.Contracts", "Zebda.Application.Cart.Contracts",
        "Zebda.Application.Identity.Contracts", "Zebda.Application.Ordering.Contracts", "Zebda.Application.Pricing.Contracts",
    })]
    [InlineData(@"^Zebda\.Api\.Endpoints\.Gamification$", new[] { "Zebda.Application.Identity.Contracts" })]
    public void Gamification_UsesOnlyTheseContracts(string namespaces, string[] allowed)
    {
        var assemblies = Assemblies.All.ToList();
        var types = assemblies.SelectMany(a => a.GetTypes()).Where(t => t.Namespace is not null).ToList();
        types.ShouldContain(t => Regex.IsMatch(t.Namespace!, namespaces));

        // Full names: NetArchTest matches a namespace as a prefix, so "Zebda.Application.Catalog" would include its contracts.
        var others = types
            .Where(t => !t.IsNested && !t.Name.Contains('<', StringComparison.Ordinal))
            .Where(t => ModuleRules.ModuleOf(t.Namespace!) is { } module && module != "Gamification" && !allowed.Contains(t.Namespace))
            .Select(t => t.FullName!)
            .ToArray();

        var result = Types.InAssemblies(assemblies)
            .That().ResideInNamespaceMatching(namespaces)
            .ShouldNot().HaveDependencyOnAny(others)
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(string.Join(", ", result.FailingTypeNames ?? []));
    }

    [Fact]
    public void DomainGamification_UsesOnlyTheBclAndDomainCommon()
    {
        var result = Types.InAssembly(Assemblies.Domain).That().ResideInNamespace("Zebda.Domain.Gamification")
            // Coverlet's tracker is injected into instrumented types only during coverage runs.
            .Should().OnlyHaveDependenciesOn("System", "Zebda.Domain.Gamification", "Zebda.Domain.Common", "Coverlet.Core.Instrumentation").GetResult();

        result.IsSuccessful.ShouldBeTrue(string.Join(", ", result.FailingTypeNames ?? []));
    }

    [Fact]
    public void DomainGamificationSources_HaveNoFloatingPoint()
    {
        var files = Directory.EnumerateFiles(Path.Combine(RepositoryRoot.Path, "src", "Zebda.Domain", "Gamification"), "*.cs", SearchOption.AllDirectories).ToList();
        files.Count.ShouldBeGreaterThan(5);
        files.SelectMany(f => FloatingPoint().Matches(File.ReadAllText(f)).Select(m => $"{Path.GetFileName(f)}: {m.Value}")).ShouldBeEmpty();
    }

    [Fact]
    public void GamificationTables_AreTheDocumentedOnes_AndNoForeignKeyCrossesTheSchema()
    {
        var options = new DbContextOptionsBuilder<ZebdaDbContext>();
        ZebdaDbContext.ConfigureNpgsql(options, "Host=localhost;Database=model_only");
        using var context = new ZebdaDbContext(options.Options);
        IModel model = context.Model;

        model.GetEntityTypes().Where(e => e.GetSchema() == Schemas.Gamification).Select(e => e.GetTableName()).ShouldBe(
            ["campaigns", "group_orders", "group_order_members", "group_order_items", "campaign_rewards", "gamification_events"], ignoreOrder: true);
        model.FindEntityType(typeof(Campaign))!.FindProperty("xmin")!.IsConcurrencyToken.ShouldBeTrue();
        model.FindEntityType(typeof(GroupOrder))!.FindProperty("xmin")!.IsConcurrencyToken.ShouldBeTrue();
        model.GetEntityTypes()
            .SelectMany(e => e.GetForeignKeys())
            .Where(fk => fk.DeclaringEntityType.GetSchema() != fk.PrincipalEntityType.GetSchema())
            .Where(fk => fk.DeclaringEntityType.GetSchema() == Schemas.Gamification || fk.PrincipalEntityType.GetSchema() == Schemas.Gamification)
            .ShouldBeEmpty();
    }

    /// <summary>Customers change these rows; the events are the trail, and admin actions write their own audit rows (05 §3.6).</summary>
    [Fact]
    public void OnlyTheCampaign_IsAuditable() =>
        Assemblies.Domain.GetTypes()
            .Where(t => t.Namespace?.StartsWith("Zebda.Domain.Gamification", StringComparison.Ordinal) == true && typeof(IAuditable).IsAssignableFrom(t))
            .ShouldBe([typeof(Campaign)]);

    [GeneratedRegex(@"\b(double|float|decimal|Double|Single|Decimal|Math\.Round|MathF)\b")]
    private static partial Regex FloatingPoint();
}
