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
}
