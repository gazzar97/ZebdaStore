using System.Reflection;
using NetArchTest.Rules;

namespace Zebda.ArchitectureTests;

/// <summary>Clean Architecture: dependencies point inward only (docs/04 §4.1).</summary>
public class LayerDependencyTests
{
    [Fact]
    public void Domain_DependsOnNoOtherZebdaProject_NorFrameworks()
    {
        AssertNoDependency(
            Assemblies.Domain,
            "Zebda.Application", "Zebda.Infrastructure", "Zebda.Api", "Zebda.Admin", "Zebda.Web",
            "Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore", "FluentValidation");
        ReferencedZebdaAssemblies(Assemblies.Domain).ShouldBeEmpty();
    }

    [Fact]
    public void Application_DoesNotDependOn_InfrastructureApiEfCoreOrAspNetCore()
    {
        AssertNoDependency(
            Assemblies.Application,
            "Zebda.Infrastructure", "Zebda.Api", "Zebda.Admin", "Zebda.Web",
            "Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore");
        ReferencedZebdaAssemblies(Assemblies.Application).ShouldBe(["Zebda.Domain"], ignoreOrder: true);
    }

    [Fact]
    public void Infrastructure_DoesNotDependOn_Api()
    {
        AssertNoDependency(Assemblies.Infrastructure, "Zebda.Api", "Zebda.Admin", "Zebda.Web");
        ReferencedZebdaAssemblies(Assemblies.Infrastructure).ShouldNotContain("Zebda.Api");
    }

    public static TheoryData<string> ClientAssemblies => new() { "Zebda.Admin", "Zebda.Web", "Zebda.ApiClient" };

    [Theory]
    [MemberData(nameof(ClientAssemblies))]
    public void Clients_OnlyTalkToTheApiThroughApiClient(string assemblyName)
    {
        var assembly = Assemblies.All.Single(a => a.GetName().Name == assemblyName);

        AssertNoDependency(assembly, "Zebda.Domain", "Zebda.Application", "Zebda.Infrastructure", "Zebda.Api.");
        ReferencedZebdaAssemblies(assembly)
            .ShouldAllBe(name => name == "Zebda.ApiClient");
    }

    private static void AssertNoDependency(Assembly assembly, params string[] forbidden)
    {
        var result = Types.InAssembly(assembly).ShouldNot().HaveDependencyOnAny(forbidden).GetResult();

        result.IsSuccessful.ShouldBeTrue(
            $"{assembly.GetName().Name} must not depend on [{string.Join(", ", forbidden)}]; offending types: " +
            string.Join(", ", result.FailingTypeNames ?? []));
    }

    private static string[] ReferencedZebdaAssemblies(Assembly assembly) =>
        assembly.GetReferencedAssemblies()
            .Select(a => a.Name!)
            .Where(n => n.StartsWith("Zebda.", StringComparison.Ordinal))
            .ToArray();
}
