using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NetArchTest.Rules;
using Zebda.Application.Ordering.Contracts;
using Zebda.Application.Rewards.Contracts;
using Zebda.Domain.Pricing;
using Zebda.Infrastructure;
using Zebda.Infrastructure.Persistence;

namespace Zebda.ArchitectureTests;

/// <summary>P3 AC 20: cart and pricing dependency, money and persistence rules.</summary>
public partial class PricingRulesTests
{
    private const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    [Theory]
    [InlineData("Zebda.Domain.Pricing")]
    [InlineData("Zebda.Domain.Cart")]
    public void DomainPricingAndCart_DoNotDependOnCatalog(string ns)
    {
        var result = Types.InAssembly(Assemblies.Domain).That().ResideInNamespace(ns)
            .ShouldNot().HaveDependencyOn("Zebda.Domain.Catalog").GetResult();

        result.IsSuccessful.ShouldBeTrue(string.Join(", ", result.FailingTypeNames ?? []));
    }

    [Theory]
    [InlineData("Zebda.Domain.Pricing")]
    [InlineData("Zebda.Domain.Cart")]
    public void DomainPricingAndCart_UseOnlyTheBclAndDomainCommon(string ns)
    {
        var result = Types.InAssembly(Assemblies.Domain).That().ResideInNamespace(ns)
            // Coverlet's tracker is injected into instrumented types only during coverage runs.
            .Should().OnlyHaveDependenciesOn("System", ns, "Zebda.Domain.Common", "Coverlet.Core.Instrumentation").GetResult();

        result.IsSuccessful.ShouldBeTrue(string.Join(", ", result.FailingTypeNames ?? []));
    }

    [Fact]
    public void DomainAssembly_ReferencesOnlyTheBcl() =>
        Assemblies.Domain.GetReferencedAssemblies().Select(a => a.Name!)
            .ShouldAllBe(name => name.StartsWith("System", StringComparison.Ordinal) || name == "netstandard" || name == "mscorlib");

    [Fact]
    public void PricingEngineAndMath_HaveNoFloatingPointInTheirSignatures()
    {
        Type[] floating = [typeof(double), typeof(float), typeof(decimal)];
        var offenders = new[] { typeof(PricingEngine), typeof(PricingMath) }
            .SelectMany(t => t.GetNestedTypes(All).Append(t))
            .SelectMany(t => t.GetFields(All).Select(f => (Owner: t, Name: f.Name, Type: f.FieldType))
                .Concat(t.GetMethods(All).SelectMany(m => m.GetParameters().Select(p => (Owner: t, Name: m.Name, Type: p.ParameterType))
                    .Append((Owner: t, Name: m.Name, Type: m.ReturnType)))))
            .Where(x => floating.Contains(Nullable.GetUnderlyingType(x.Type) ?? x.Type))
            .Select(x => $"{x.Owner.Name}.{x.Name}")
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("PricingEngine.cs")]
    [InlineData("PricingMath.cs")]
    [InlineData("PricingInput.cs")]
    public void PricingSources_HaveNoFloatingPointCode(string file)
    {
        var source = File.ReadAllText(Path.Combine(RepositoryRoot.Path, "src", "Zebda.Domain", "Pricing", file));
        var code = Comments().Replace(source, string.Empty);

        FloatingPoint().Matches(code).Select(m => m.Value).ShouldBeEmpty();
    }

    [Fact]
    public void ContractImplementations_AreRegistered()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:Zebda"] = "Host=localhost;Database=di_only" })
            .Build();
        var services = new ServiceCollection().AddLogging();
        services.AddInfrastructure(configuration, runtimeServices: false);

        // The real order history (P4) replaced the P3 stub; rewards credit stays a stub until P5.
        services.Single(d => d.ServiceType == typeof(ICustomerOrderHistory)).ImplementationType!.Name.ShouldBe("CustomerOrderHistory");
        services.Single(d => d.ServiceType == typeof(IRewardCreditReader)).ImplementationType!.Name.ShouldBe("ZeroRewardCredit");
    }

    [Fact]
    public void CartAndPricingForeignKeys_StayInsideTheirSchema()
    {
        var options = new DbContextOptionsBuilder<ZebdaDbContext>();
        ZebdaDbContext.ConfigureNpgsql(options, "Host=localhost;Database=model_only");
        using var context = new ZebdaDbContext(options.Options);
        IModel model = context.Model;

        var crossing = model.GetEntityTypes()
            .Where(e => e.GetSchema() is "cart" or "pricing")
            .SelectMany(e => e.GetForeignKeys())
            .Where(fk => fk.PrincipalEntityType.GetSchema() != fk.DeclaringEntityType.GetSchema())
            .Select(fk => $"{fk.DeclaringEntityType.ClrType.Name} -> {fk.PrincipalEntityType.ClrType.Name}")
            .ToList();

        crossing.ShouldBeEmpty();
        model.FindEntityType(typeof(Promotion))!.FindProperty("xmin")!.IsConcurrencyToken.ShouldBeTrue();
        model.FindEntityType(typeof(PromoCode))!.FindProperty("xmin")!.IsConcurrencyToken.ShouldBeTrue();
    }

    [GeneratedRegex(@"//[^\n]*|/\*.*?\*/", RegexOptions.Singleline)]
    private static partial Regex Comments();

    [GeneratedRegex(@"\b(double|float|decimal|Double|Single|Decimal|Math\.Round|MathF)\b|\d+(\.\d+)?[mMfFdD]\b")]
    private static partial Regex FloatingPoint();
}
