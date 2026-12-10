namespace Zebda.ArchitectureTests;

public class ModuleBoundaryTests
{
    [Fact]
    public void ProductionModules_DependOnlyOnOtherModulesContracts()
    {
        var violations = ModuleRules.FindViolations(Assemblies.All.ToList());

        violations.ShouldBeEmpty(string.Join(Environment.NewLine, violations));
    }

    [Fact]
    public void RuleHelper_ReportsFixtureViolation_AndAllowsContracts()
    {
        var violations = ModuleRules.FindViolations([typeof(ModuleBoundaryTests).Assembly]);

        violations.ShouldContain(v => v.StartsWith("Zebda.Fixtures.Ordering.ViolatingOrderService", StringComparison.Ordinal));
        violations.ShouldNotContain(v => v.Contains("CompliantOrderService", StringComparison.Ordinal));
        violations.Count.ShouldBe(1);
    }

    [Theory]
    [InlineData("Zebda.Application.Catalog", "Catalog")]
    [InlineData("Zebda.Application.Catalog.Contracts", "Catalog")]
    [InlineData("Zebda.Api.Endpoints.Platform", "Platform")]
    [InlineData("Zebda.Infrastructure.Persistence", null)]
    [InlineData("Zebda.Domain", null)]
    [InlineData("Other.Application.Catalog", null)]
    public void ModuleOf_FindsModuleSegment(string ns, string? expected) =>
        ModuleRules.ModuleOf(ns).ShouldBe(expected);

    [Fact]
    public void EveryModule_HasAnApplicationMarker()
    {
        var markers = Assemblies.Application.GetTypes()
            .Where(t => t.Name.EndsWith("Module", StringComparison.Ordinal))
            .Select(t => ModuleRules.ModuleOf(t.Namespace!))
            .ToList();

        markers.ShouldBe(ModuleRules.Modules, ignoreOrder: true);
    }
}
