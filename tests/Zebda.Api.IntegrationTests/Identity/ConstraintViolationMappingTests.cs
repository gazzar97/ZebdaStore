using Microsoft.Extensions.DependencyInjection;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Application.Abstractions;
using Zebda.Application.Identity.Abstractions;
using Zebda.Domain.Identity;

namespace Zebda.Api.IntegrationTests.Identity;

/// <summary>S2/S3: the unit of work turns PostgreSQL 23505/23503 into <see cref="ConstraintViolationException"/>.</summary>
[Collection(ApiCollection.Name)]
public class ConstraintViolationMappingTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task DuplicateAdminEmail_IsAUniqueViolation()
    {
        var existing = await factory.CreateAdminAsync(["OrdersManager"]);
        await using var scope = factory.Services.CreateAsyncScope();
        var admins = scope.ServiceProvider.GetRequiredService<IAdminUserRepository>();
        admins.Add(AdminUser.Create(existing.Email, "نسخة", "hash", mustChangePassword: true, DateTimeOffset.UtcNow));

        var ex = await Should.ThrowAsync<ConstraintViolationException>(() => scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(Ct));

        ex.Kind.ShouldBe(ConstraintViolationKind.Unique);
        ex.ConstraintName.ShouldBe(IdentityConstraints.AdminUserEmail);
    }

    [Fact]
    public async Task DeletingARoleThatIsStillAssigned_IsAForeignKeyViolation()
    {
        var roleName = "مؤقت-" + Guid.NewGuid().ToString("N")[..6];
        await using (var setup = factory.CreateDbContext())
        {
            setup.AdminRoles.Add(AdminRole.Create(roleName, null, ["orders.read"], isSystem: false, DateTimeOffset.UtcNow));
            await setup.SaveChangesAsync(Ct);
        }

        await factory.CreateAdminAsync([roleName]);
        await using var scope = factory.Services.CreateAsyncScope();
        var roles = scope.ServiceProvider.GetRequiredService<IAdminRoleRepository>();
        var roleId = await factory.RoleIdAsync(roleName);
        var role = (await roles.GetByIdAsync(roleId, Ct))!;
        roles.Remove(role);

        var ex = await Should.ThrowAsync<ConstraintViolationException>(() => scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(Ct));

        ex.Kind.ShouldBe(ConstraintViolationKind.ForeignKey);
        ex.ConstraintName.ShouldBe(IdentityConstraints.AdminUserRoleRole);
    }

    [Fact]
    public async Task RoleNamesDifferingOnlyInCase_AreAUniqueViolationOfTheLowerNameIndex()
    {
        var name = "Ops" + Guid.NewGuid().ToString("N")[..6];
        await using (var setup = factory.CreateDbContext())
        {
            setup.AdminRoles.Add(AdminRole.Create(name, null, ["orders.read"], isSystem: false, DateTimeOffset.UtcNow));
            await setup.SaveChangesAsync(Ct);
        }

        // Bypasses the handler pre-check (NameExistsAsync) to hit the database rule directly.
        await using var scope = factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<IAdminRoleRepository>()
            .Add(AdminRole.Create(name.ToLowerInvariant(), null, ["orders.read"], isSystem: false, DateTimeOffset.UtcNow));

        var ex = await Should.ThrowAsync<ConstraintViolationException>(() => scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(Ct));

        ex.Kind.ShouldBe(ConstraintViolationKind.Unique);
        ex.ConstraintName.ShouldBe(IdentityConstraints.AdminRoleNameLower);
    }
}
