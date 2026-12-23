using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using NetArchTest.Rules;
using Zebda.Application.Rewards.Contracts;
using Zebda.Domain.Common;
using Zebda.Infrastructure.Persistence;

namespace Zebda.ArchitectureTests;

/// <summary>P5 A1, A3b, A4a: the Rewards module knows only three contracts, and stands alone in the domain and in the database.</summary>
public partial class RewardsRulesTests
{
    /// <summary>Order events and numbers, customers and admins that exist, and the default expiry; nothing else.</summary>
    [Fact]
    public void Rewards_DependsOnNoOtherModule_ExceptThreeContracts()
    {
        string[] allowed = ["Zebda.Application.Ordering.Contracts", "Zebda.Application.Identity.Contracts", "Zebda.Application.Platform.Contracts"];
        var assemblies = Assemblies.All.ToList();
        var types = assemblies.SelectMany(a => a.GetTypes()).Where(t => t.Namespace is not null).ToList();

        // Full names: NetArchTest matches a namespace as a prefix, so "Zebda.Application.Ordering" would include its contracts.
        var others = types
            .Where(t => !t.IsNested && !t.Name.Contains('<', StringComparison.Ordinal))
            .Where(t => ModuleRules.ModuleOf(t.Namespace!) is { } module && module != "Rewards" && !allowed.Contains(t.Namespace))
            .Select(t => t.FullName!)
            .ToArray();
        types.Count(t => ModuleRules.ModuleOf(t.Namespace!) == "Rewards").ShouldBeGreaterThan(10);

        var result = Types.InAssemblies(assemblies)
            .That().ResideInNamespaceMatching(@"^Zebda\.\w+\.Rewards(\.|$)")
            .ShouldNot().HaveDependencyOnAny(others)
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(string.Join(", ", result.FailingTypeNames ?? []));
    }

    /// <summary>P5 A4a: only an admin adjusts credit, through the endpoint; no other module can.</summary>
    [Fact]
    public void LedgerContract_HasNoAdjustment() =>
        typeof(IRewardLedger).GetMethods().Select(m => m.Name).ShouldBe(
            ["AddPendingAsync", "GrantAsync", "VoidPendingAsync", "ReverseGrantedAsync", "TrySpendAsync", "RestoreSpendAsync"], ignoreOrder: true);

    [Fact]
    public void DomainRewards_UsesOnlyTheBclAndDomainCommon()
    {
        var result = Types.InAssembly(Assemblies.Domain).That().ResideInNamespace("Zebda.Domain.Rewards")
            // Coverlet's tracker is injected into instrumented types only during coverage runs.
            .Should().OnlyHaveDependenciesOn("System", "Zebda.Domain.Rewards", "Zebda.Domain.Common", "Coverlet.Core.Instrumentation").GetResult();

        result.IsSuccessful.ShouldBeTrue(string.Join(", ", result.FailingTypeNames ?? []));
    }

    [Fact]
    public void RewardsTables_AreNotAuditable_AndNoForeignKeyCrossesTheSchema()
    {
        var options = new DbContextOptionsBuilder<ZebdaDbContext>();
        ZebdaDbContext.ConfigureNpgsql(options, "Host=localhost;Database=model_only");
        using var context = new ZebdaDbContext(options.Options);
        IModel model = context.Model;

        var rewards = model.GetEntityTypes().Where(e => e.GetSchema() == Schemas.Rewards).ToList();
        rewards.Select(e => e.GetTableName()).ShouldBe(["reward_ledger", "reward_spend_allocations", "reward_balances"], ignoreOrder: true);
        rewards.ShouldAllBe(e => !typeof(IAuditable).IsAssignableFrom(e.ClrType));

        model.GetEntityTypes()
            .SelectMany(e => e.GetForeignKeys())
            .Where(fk => fk.DeclaringEntityType.GetSchema() != fk.PrincipalEntityType.GetSchema())
            .Where(fk => fk.DeclaringEntityType.GetSchema() == Schemas.Rewards || fk.PrincipalEntityType.GetSchema() == Schemas.Rewards)
            .ShouldBeEmpty();
    }

    [Fact]
    public void DomainRewardsSources_HaveNoFloatingPoint()
    {
        var directory = Path.Combine(RepositoryRoot.Path, "src", "Zebda.Domain", "Rewards");
        Directory.EnumerateFiles(directory, "*.cs")
            .SelectMany(f => FloatingPoint().Matches(File.ReadAllText(f)).Select(m => $"{Path.GetFileName(f)}: {m.Value}"))
            .ShouldBeEmpty();
    }

    [GeneratedRegex(@"\b(double|float|decimal|Double|Single|Decimal|Math\.Round|MathF)\b")]
    private static partial Regex FloatingPoint();
}
