using System.Text.RegularExpressions;
using NetArchTest.Rules;
using Zebda.Domain.Common;
using Zebda.Domain.Ordering;

namespace Zebda.ArchitectureTests;

/// <summary>P4 AC 21: Ordering dependency, money and audit rules.</summary>
public partial class OrderingRulesTests
{
    [Fact]
    public void DomainOrdering_UsesOnlyTheBclAndDomainCommon()
    {
        var result = Types.InAssembly(Assemblies.Domain).That().ResideInNamespace("Zebda.Domain.Ordering")
            // Coverlet's tracker is injected into instrumented types only during coverage runs.
            .Should().OnlyHaveDependenciesOn("System", "Zebda.Domain.Ordering", "Zebda.Domain.Common", "Coverlet.Core.Instrumentation").GetResult();

        result.IsSuccessful.ShouldBeTrue(string.Join(", ", result.FailingTypeNames ?? []));
    }

    [Theory]
    [InlineData("Zebda.Application.Catalog")]
    [InlineData("Zebda.Application.Pricing")]
    [InlineData("Zebda.Application.Identity")]
    [InlineData("Zebda.Application.Cart")]
    public void OtherModules_SeeOnlyTheOrderingContracts(string ns)
    {
        var result = Types.InAssembly(Assemblies.Application).That().ResideInNamespace(ns)
            .ShouldNot().HaveDependencyOnAny("Zebda.Application.Ordering.Abstractions", "Zebda.Application.Ordering.Checkout", "Zebda.Application.Ordering.Orders",
                "Zebda.Application.Ordering.Admin", "Zebda.Application.Ordering.Handlers", "Zebda.Domain.Ordering")
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(string.Join(", ", result.FailingTypeNames ?? []));
    }

    [Fact]
    public void ApplicationOrdering_UsesOtherModulesOnlyThroughContracts()
    {
        var result = Types.InAssembly(Assemblies.Application).That().ResideInNamespace("Zebda.Application.Ordering")
            .ShouldNot().HaveDependencyOnAny(
                "Zebda.Application.Identity.Abstractions", "Zebda.Application.Identity.Profile", "Zebda.Domain.Identity",
                "Zebda.Application.Cart.ICartRepository", "Zebda.Application.Cart.CartPricer", "Zebda.Domain.Cart",
                "Zebda.Application.Catalog.Abstractions", "Zebda.Domain.Catalog",
                "Zebda.Domain.Pricing")
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(string.Join(", ", result.FailingTypeNames ?? []));
    }

    [Fact]
    public void Order_IsNotAuditable() => typeof(IAuditable).IsAssignableFrom(typeof(Order)).ShouldBeFalse();

    [Fact]
    public void DomainOrderingSources_HaveNoFloatingPoint()
    {
        var directory = Path.Combine(RepositoryRoot.Path, "src", "Zebda.Domain", "Ordering");
        var offenders = Directory.EnumerateFiles(directory, "*.cs")
            .SelectMany(f => FloatingPoint().Matches(Comments().Replace(File.ReadAllText(f), string.Empty)).Select(m => $"{Path.GetFileName(f)}: {m.Value}"))
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [Fact]
    public void CheckoutHandler_HasNoFloatingPoint()
    {
        var source = File.ReadAllText(Path.Combine(RepositoryRoot.Path, "src", "Zebda.Application", "Ordering", "Checkout", "PlaceOrderHandler.cs"));

        FloatingPoint().Matches(Comments().Replace(source, string.Empty)).Select(m => m.Value).ShouldBeEmpty();
    }

    [GeneratedRegex(@"//.*?$|/\*.*?\*/", RegexOptions.Multiline | RegexOptions.Singleline)]
    private static partial Regex Comments();

    [GeneratedRegex(@"\b(double|float|decimal|Double|Single|Decimal|Math\.Round|MathF)\b|\b\d+(\.\d+)?[mMfFdD]\b")]
    private static partial Regex FloatingPoint();
}
