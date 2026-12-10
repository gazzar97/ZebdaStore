using System.Reflection;
using System.Text.RegularExpressions;
using NetArchTest.Rules;

namespace Zebda.ArchitectureTests;

/// <summary>
/// Module boundary rule (docs/04 §4.2): a type in <c>Zebda.*.&lt;ModuleA&gt;</c> must not depend on a type in
/// <c>Zebda.*.&lt;ModuleB&gt;</c>, except the public contract <c>Zebda.Application.&lt;ModuleB&gt;.Contracts</c>.
/// </summary>
public static class ModuleRules
{
    public static IReadOnlyList<string> Modules { get; } =
    [
        "Identity", "Catalog", "Cart", "Pricing", "Ordering", "Gamification", "Rewards", "Notifications", "Platform",
    ];

    /// <summary>Returns <c>"Type -&gt; module"</c> descriptions of every violation in <paramref name="assemblies"/>.</summary>
    public static IReadOnlyList<string> FindViolations(IReadOnlyCollection<Assembly> assemblies)
    {
        var types = assemblies
            .SelectMany(a => a.GetTypes())
            .Where(t => t.Namespace is not null && !t.IsNested && !t.Name.Contains('<', StringComparison.Ordinal))
            .ToList();

        var violations = new List<string>();
        foreach (var module in Modules)
        {
            var namespaces = types
                .Select(t => t.Namespace!)
                .Distinct(StringComparer.Ordinal)
                .Where(ns => ModuleOf(ns) == module)
                .ToList();

            var forbidden = types
                .Where(t => ModuleOf(t.Namespace!) is { } other && other != module && !IsContract(t.Namespace!, other))
                .Select(t => t.FullName!)
                .ToArray();

            if (namespaces.Count == 0 || forbidden.Length == 0)
            {
                continue;
            }

            foreach (var ns in namespaces)
            {
                var result = Types.InAssemblies(assemblies)
                    .That().ResideInNamespaceMatching($"^{Regex.Escape(ns)}$")
                    .ShouldNot().HaveDependencyOnAny(forbidden)
                    .GetResult();

                if (!result.IsSuccessful)
                {
                    violations.AddRange((result.FailingTypeNames ?? []).Select(name => $"{name} ({module}) depends on another module's internals"));
                }
            }
        }

        return violations;
    }

    /// <summary>The module of a namespace: the first segment after <c>Zebda.&lt;Layer&gt;</c> that names a module.</summary>
    public static string? ModuleOf(string ns)
    {
        var segments = ns.Split('.');
        if (segments.Length < 3 || segments[0] != "Zebda")
        {
            return null;
        }

        return segments.Skip(2).FirstOrDefault(s => Modules.Contains(s, StringComparer.Ordinal));
    }

    private static bool IsContract(string ns, string module)
    {
        var contracts = $"Zebda.Application.{module}.Contracts";
        return ns == contracts || ns.StartsWith(contracts + ".", StringComparison.Ordinal);
    }
}
