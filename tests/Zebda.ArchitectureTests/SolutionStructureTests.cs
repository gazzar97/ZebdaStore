using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Zebda.ArchitectureTests;

/// <summary>AC 3 + DS A1: the 8 src (incl. Zebda.Ui) + 6 test projects of docs/04 §9, net10.0, central package versions, no banned packages.</summary>
public partial class SolutionStructureTests
{
    private static readonly string[] ExpectedProjects =
    [
        "src/Zebda.Domain/Zebda.Domain.csproj",
        "src/Zebda.Application/Zebda.Application.csproj",
        "src/Zebda.Infrastructure/Zebda.Infrastructure.csproj",
        "src/Zebda.Api/Zebda.Api.csproj",
        "src/Zebda.ApiClient/Zebda.ApiClient.csproj",
        "src/Zebda.Admin/Zebda.Admin.csproj",
        "src/Zebda.Web/Zebda.Web.csproj",
        "src/Zebda.Ui/Zebda.Ui.csproj",
        "tests/Zebda.Domain.Tests/Zebda.Domain.Tests.csproj",
        "tests/Zebda.Application.Tests/Zebda.Application.Tests.csproj",
        "tests/Zebda.Api.IntegrationTests/Zebda.Api.IntegrationTests.csproj",
        "tests/Zebda.ArchitectureTests/Zebda.ArchitectureTests.csproj",
        "tests/Zebda.Admin.Tests/Zebda.Admin.Tests.csproj",
        "tests/Zebda.Web.Tests/Zebda.Web.Tests.csproj",
    ];

    // D-021: commercial licences / avoided by design.
    private static readonly string[] BannedPackages = ["MediatR", "AutoMapper", "FluentAssertions"];

    [Fact]
    public void Solution_ContainsExactlyTheDocumentedProjects()
    {
        var solution = File.ReadAllText(Path.Combine(RepositoryRoot.Path, "Zebda.sln"));

        var projects = SolutionProjectPattern().Matches(solution)
            .Select(m => m.Groups["path"].Value.Replace('\\', '/'))
            .Where(p => p.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase))
            .ToList();

        projects.ShouldBe(ExpectedProjects, ignoreOrder: true);
    }

    [Fact]
    public void AllProjects_TargetNet10_WithCentralPackageVersions()
    {
        var buildProps = XDocument.Load(Path.Combine(RepositoryRoot.Path, "Directory.Build.props"));
        buildProps.Descendants("TargetFramework").Single().Value.ShouldBe("net10.0");
        buildProps.Descendants("ManagePackageVersionsCentrally").Single().Value.ShouldBe("true");

        foreach (var project in ExpectedProjects)
        {
            var xml = XDocument.Load(Path.Combine(RepositoryRoot.Path, project));

            xml.Descendants("TargetFramework").ShouldBeEmpty($"{project} must inherit net10.0 from Directory.Build.props");
            xml.Descendants("TargetFrameworks").ShouldBeEmpty($"{project} must not multi-target");
            xml.Descendants("PackageReference")
                .Where(p => p.Attribute("Version") is not null || p.Element("Version") is not null)
                .ShouldBeEmpty($"{project} must take package versions from Directory.Packages.props");
        }
    }

    [Fact]
    public void NoProject_ReferencesBannedPackages_DirectlyOrTransitively()
    {
        var centralVersions = File.ReadAllText(Path.Combine(RepositoryRoot.Path, "Directory.Packages.props"));
        foreach (var banned in BannedPackages)
        {
            centralVersions.ShouldNotContain($"Include=\"{banned}", Case.Insensitive);
        }

        foreach (var project in ExpectedProjects)
        {
            var assets = Path.Combine(RepositoryRoot.Path, Path.GetDirectoryName(project)!, "obj", "project.assets.json");
            File.Exists(assets).ShouldBeTrue($"{assets} missing; run dotnet restore first");

            using var json = JsonDocument.Parse(File.ReadAllText(assets));
            var libraries = json.RootElement.GetProperty("libraries").EnumerateObject()
                .Select(p => p.Name.Split('/')[0])
                .ToList();

            var found = libraries.Where(l => BannedPackages.Any(b => l.StartsWith(b, StringComparison.OrdinalIgnoreCase))).ToList();
            found.ShouldBeEmpty($"{project} references banned packages: {string.Join(", ", found)}");
        }
    }

    [GeneratedRegex(@"^Project\(""\{[^}]+\}""\)\s*=\s*""[^""]+"",\s*""(?<path>[^""]+)""", RegexOptions.Multiline)]
    private static partial Regex SolutionProjectPattern();
}
