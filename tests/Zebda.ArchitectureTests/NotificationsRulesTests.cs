using NetArchTest.Rules;
using Zebda.Domain.Common;

namespace Zebda.ArchitectureTests;

/// <summary>P4 Part B (B1): the Notifications domain is self-contained.</summary>
public class NotificationsRulesTests
{
    [Fact]
    public void DomainNotifications_UsesOnlyTheBclAndDomainCommon()
    {
        var result = Types.InAssembly(Assemblies.Domain).That().ResideInNamespace("Zebda.Domain.Notifications")
            // Coverlet's tracker is injected into instrumented types only during coverage runs.
            .Should().OnlyHaveDependenciesOn("System", "Zebda.Domain.Notifications", "Zebda.Domain.Common", "Coverlet.Core.Instrumentation").GetResult();

        result.IsSuccessful.ShouldBeTrue(string.Join(", ", result.FailingTypeNames ?? []));
    }

    [Fact]
    public void Notification_IsNotAuditable() =>
        typeof(IAuditable).IsAssignableFrom(typeof(Zebda.Domain.Notifications.Notification)).ShouldBeFalse();

    [Fact]
    public void OtherModules_DoNotUseTheNotificationsDomain()
    {
        var result = Types.InAssemblies([Assemblies.Domain, Assemblies.Application, Assemblies.Infrastructure])
            .That().DoNotResideInNamespaceStartingWith("Zebda.Domain.Notifications")
            .And().DoNotResideInNamespaceStartingWith("Zebda.Application.Notifications")
            .And().DoNotResideInNamespaceStartingWith("Zebda.Infrastructure.Notifications")
            .And().DoNotResideInNamespace("Zebda.Infrastructure.Persistence")
            .And().DoNotResideInNamespace("Zebda.Infrastructure.Persistence.Migrations")
            .ShouldNot().HaveDependencyOn("Zebda.Domain.Notifications").GetResult();

        result.IsSuccessful.ShouldBeTrue(string.Join(", ", result.FailingTypeNames ?? []));
    }

    /// <summary>B2 / AC 11: Google.Apis.Auth (FCM access tokens) is referenced by Infrastructure only.</summary>
    [Fact]
    public void GoogleApisAuth_IsReferencedByInfrastructureOnly()
    {
        foreach (var assembly in Assemblies.All.Where(a => a != Assemblies.Infrastructure))
        {
            assembly.GetReferencedAssemblies().Select(a => a.Name).ShouldNotContain(n => n != null && n.StartsWith("Google.Apis", StringComparison.Ordinal), assembly.GetName().Name);
            Types.InAssembly(assembly).ShouldNot().HaveDependencyOn("Google.Apis").GetResult().IsSuccessful.ShouldBeTrue(assembly.GetName().Name);
        }

        Assemblies.Infrastructure.GetReferencedAssemblies().Select(a => a.Name).ShouldContain("Google.Apis.Auth");

        var projects = Directory.GetFiles(Path.Combine(RepositoryRoot.Path, "src"), "*.csproj", SearchOption.AllDirectories)
            .Where(p => File.ReadAllText(p).Contains("\"Google.Apis.Auth\"", StringComparison.Ordinal))
            .Select(Path.GetFileNameWithoutExtension);
        projects.ShouldBe(["Zebda.Infrastructure"]);
    }

    /// <summary>B2: the push port lives in Notifications; the push target is Identity's contract (Identity owns the tokens).</summary>
    [Fact]
    public void PushTypes_LiveWhereTheModuleRulesAllow()
    {
        typeof(Zebda.Application.Notifications.Abstractions.IPushSender).Namespace.ShouldBe("Zebda.Application.Notifications.Abstractions");
        typeof(Zebda.Application.Identity.Contracts.PushTarget).Namespace.ShouldBe("Zebda.Application.Identity.Contracts");
    }
}
