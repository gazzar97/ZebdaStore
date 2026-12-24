using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Zebda.Domain.Common;
using Zebda.Infrastructure.Persistence;

namespace Zebda.ArchitectureTests;

/// <summary>
/// P1 AC 24 (docs/05 §3.1): secrets are CLR properties marked <see cref="AuditIgnoreAttribute"/> (the audit
/// interceptor can only exclude CLR properties) and auditable entities have no shadow properties except keys/xmin.
/// </summary>
public class PersistenceModelTests
{
    private static IModel Model()
    {
        var options = new DbContextOptionsBuilder<ZebdaDbContext>();
        ZebdaDbContext.ConfigureNpgsql(options, "Host=localhost;Database=model_only");
        using var context = new ZebdaDbContext(options.Options);
        return context.Model;
    }

    private static bool IsSecret(string name) =>
        name.EndsWith("Hash", StringComparison.Ordinal) || name.Contains("Secret", StringComparison.Ordinal);

    [Fact]
    public void SecretBearingProperties_AreClrPropertiesMarkedAuditIgnore()
    {
        var secrets = Model().GetEntityTypes()
            .SelectMany(e => e.GetProperties().Where(p => IsSecret(p.Name)).Select(p => (Entity: e, Property: p)))
            .ToList();

        secrets.Select(s => $"{s.Entity.ClrType.Name}.{s.Property.Name}").ShouldBe(
            [
                "OtpChallenge.CodeHash", "RefreshToken.TokenHash", "AdminRefreshToken.TokenHash", "AdminUser.PasswordHash",
                "AdminUser.TotpSecretEncrypted", "CustomerDevice.DeviceIdHash", "IdempotencyRecord.RequestHash", "Customer.PasswordHash",
                "GroupOrderMember.JoinDeviceHash",
            ],
            ignoreOrder: true);

        var violations = secrets
            .Where(s => s.Property.IsShadowProperty() || s.Property.PropertyInfo?.IsDefined(typeof(AuditIgnoreAttribute), inherit: true) != true)
            .Select(s => $"{s.Entity.ClrType.Name}.{s.Property.Name}")
            .ToList();

        violations.ShouldBeEmpty();
    }

    [Fact]
    public void AuditableEntities_HaveNoShadowPropertiesExceptKeysAndXmin()
    {
        var violations = Model().GetEntityTypes()
            .Where(e => typeof(IAuditable).IsAssignableFrom(e.ClrType))
            .SelectMany(e => e.GetProperties()
                .Where(p => p.IsShadowProperty() && p.Name != "xmin" && !p.IsKey() && !p.IsForeignKey())
                .Select(p => $"{e.ClrType.Name}.{p.Name}"))
            .ToList();

        violations.ShouldBeEmpty();
    }

    [Fact]
    public void IdentityAuditableEntities_AreTheDocumentedOnes()
    {
        Model().GetEntityTypes()
            .Where(e => typeof(IAuditable).IsAssignableFrom(e.ClrType) && e.GetSchema() == "identity")
            .Select(e => e.ClrType.Name)
            .ShouldBe(["Customer", "AdminUser", "AdminRole", "AdminRolePermission", "AdminUserRole"], ignoreOrder: true);
    }

    [Fact]
    public void Application_DoesNotReferenceAspNetCoreIdentity()
    {
        var application = typeof(Zebda.Application.AssemblyReference).Assembly;

        application.GetReferencedAssemblies().Select(a => a.Name).ShouldNotContain("Microsoft.Extensions.Identity.Core");
        NetArchTest.Rules.Types.InAssembly(application).ShouldNot().HaveDependencyOn("Microsoft.AspNetCore.Identity").GetResult().IsSuccessful.ShouldBeTrue();
        typeof(Zebda.Infrastructure.DependencyInjection).Assembly.GetReferencedAssemblies().Select(a => a.Name).ShouldContain("Microsoft.Extensions.Identity.Core");
    }
}
