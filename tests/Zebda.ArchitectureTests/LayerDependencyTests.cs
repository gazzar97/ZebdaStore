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
            .ShouldAllBe(name => name == "Zebda.ApiClient" || (name == "Zebda.Ui" && assemblyName != "Zebda.ApiClient"));
    }

    /// <summary>DS A1: the design-system RCL carries only tokens and static assets (docs/13 §2).</summary>
    [Fact]
    public void Ui_DependsOnNoOtherZebdaAssembly_NorMudBlazor()
    {
        AssertNoDependency(
            Assemblies.Ui,
            "Zebda.Domain", "Zebda.Application", "Zebda.Infrastructure", "Zebda.Api", "Zebda.ApiClient", "Zebda.Admin", "Zebda.Web",
            "MudBlazor");
        ReferencedZebdaAssemblies(Assemblies.Ui).ShouldBeEmpty();
        Assemblies.Ui.GetReferencedAssemblies().Select(a => a.Name).ShouldNotContain("MudBlazor");
    }

    /// <summary>DS A1: <c>Zebda.Ui</c> has no package or project references at all.</summary>
    [Fact]
    public void UiProject_HasNoPackageOrProjectReferences()
    {
        var project = System.Xml.Linq.XDocument.Load(Path.Combine(RepositoryRoot.Path, "src", "Zebda.Ui", "Zebda.Ui.csproj"));

        project.Root!.Attribute("Sdk")!.Value.ShouldBe("Microsoft.NET.Sdk.Razor");
        project.Descendants("PackageReference").ShouldBeEmpty();
        project.Descendants("ProjectReference").ShouldBeEmpty();
        project.Descendants("FrameworkReference").ShouldBeEmpty();
    }

    [Theory]
    [InlineData("Zebda.Admin")]
    [InlineData("Zebda.Web")]
    public void WebApps_ReferenceTheUiProject(string app)
    {
        var project = System.Xml.Linq.XDocument.Load(Path.Combine(RepositoryRoot.Path, "src", app, app + ".csproj"));

        project.Descendants("ProjectReference").Select(r => r.Attribute("Include")!.Value.Replace('\\', '/'))
            .ShouldContain("../Zebda.Ui/Zebda.Ui.csproj");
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
