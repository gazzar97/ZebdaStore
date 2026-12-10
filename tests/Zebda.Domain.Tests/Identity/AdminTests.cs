using Zebda.Domain.Identity;

namespace Zebda.Domain.Tests.Identity;

public class AdminUserTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 10, 0, 0, TimeSpan.Zero);

    private static AdminUser New() => AdminUser.Create("  Owner@Zebda.Test ", " المالك ", "hash", mustChangePassword: true, Now);

    [Fact]
    public void Create_NormalisesEmailAndName()
    {
        var admin = New();

        admin.Email.ShouldBe("owner@zebda.test");
        admin.FullName.ShouldBe("المالك");
        admin.IsActive.ShouldBeTrue();
        admin.MustChangePassword.ShouldBeTrue();
        AdminUser.NormalizeEmail(null!).ShouldBe(string.Empty);
    }

    [Fact]
    public void FifthFailure_StartsALockout_AndResetsTheCounter()
    {
        var admin = New();
        for (var i = 1; i <= 4; i++)
        {
            admin.RecordFailedLogin(Now, 5, TimeSpan.FromMinutes(15)).ShouldBeFalse();
        }

        admin.FailedLoginCount.ShouldBe(4);
        admin.RecordFailedLogin(Now, 5, TimeSpan.FromMinutes(15)).ShouldBeTrue();

        admin.FailedLoginCount.ShouldBe(0);
        admin.IsLockedOut(Now.AddMinutes(14)).ShouldBeTrue();
        admin.RemainingLockout(Now.AddMinutes(10)).ShouldBe(TimeSpan.FromMinutes(5));
        admin.IsLockedOut(Now.AddMinutes(15)).ShouldBeFalse();
        admin.RemainingLockout(Now.AddMinutes(15)).ShouldBe(TimeSpan.Zero);
    }

    [Fact]
    public void SuccessfulLogin_ClearsFailuresAndLockout()
    {
        var admin = New();
        admin.RecordFailedLogin(Now, 5, TimeSpan.FromMinutes(15));

        admin.RecordSuccessfulLogin(Now.AddMinutes(1));

        admin.FailedLoginCount.ShouldBe(0);
        admin.LockoutUntil.ShouldBeNull();
        admin.LastLoginAt.ShouldBe(Now.AddMinutes(1));
    }

    [Fact]
    public void ResetPassword_ForcesAChange_AndClearsTheLockout()
    {
        var admin = New();
        admin.SetPassword("new", mustChangePassword: false, Now);
        for (var i = 0; i < 5; i++)
        {
            admin.RecordFailedLogin(Now, 5, TimeSpan.FromMinutes(15));
        }

        admin.ResetPassword("temp", Now.AddMinutes(1));

        admin.PasswordHash.ShouldBe("temp");
        admin.MustChangePassword.ShouldBeTrue();
        admin.LockoutUntil.ShouldBeNull();
        admin.FailedLoginCount.ShouldBe(0);
        admin.UpdatedAt.ShouldBe(Now.AddMinutes(1));
    }

    [Fact]
    public void RenameDeactivateActivate_AndAssignRoles()
    {
        var admin = New();
        Guid a = Guid.CreateVersion7(), b = Guid.CreateVersion7(), c = Guid.CreateVersion7();

        admin.Rename("  مدير  ", Now);
        admin.Deactivate(Now);
        admin.IsActive.ShouldBeFalse();
        admin.Activate(Now.AddMinutes(1));
        admin.IsActive.ShouldBeTrue();
        admin.AssignRoles([a, b], Now);
        admin.AssignRoles([b, c, c], Now.AddMinutes(2));
        admin.Touch(Now.AddMinutes(3));

        admin.FullName.ShouldBe("مدير");
        admin.Roles.Select(r => r.RoleId).ShouldBe([b, c], ignoreOrder: true);
        admin.Roles.ShouldAllBe(r => r.AdminUserId == admin.Id);
        admin.UpdatedAt.ShouldBe(Now.AddMinutes(3));
    }
}

public class AdminRoleTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_DeduplicatesPermissions_AndNormalisesDescription()
    {
        var role = AdminRole.Create(" Support ", "  ", ["orders.read", "orders.read", "customers.read"], isSystem: false, Now);

        role.Name.ShouldBe("Support");
        role.Description.ShouldBeNull();
        role.PermissionKeys.ShouldBe(["orders.read", "customers.read"], ignoreOrder: true);
        role.Permissions.ShouldAllBe(p => p.RoleId == role.Id);
        role.IsSuperAdmin.ShouldBeFalse();
        role.EnsureDeletable().IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void CustomRole_CanBeRenamedAndEdited()
    {
        var role = AdminRole.Create("Support", null, ["orders.read"], false, Now);

        role.Update("Help desk", " خدمة ", ["customers.read"], Now.AddMinutes(1)).IsSuccess.ShouldBeTrue();

        role.Name.ShouldBe("Help desk");
        role.Description.ShouldBe("خدمة");
        role.PermissionKeys.ShouldBe(["customers.read"]);
        role.UpdatedAt.ShouldBe(Now.AddMinutes(1));
    }

    [Fact]
    public void SystemRole_CannotBeRenamedOrDeleted_ButItsPermissionsCanChange()
    {
        var role = AdminRole.Create("CatalogManager", null, ["catalog.read"], isSystem: true, Now);

        role.Update("Catalog", null, ["catalog.read"], Now).Error.ShouldBe(IdentityErrors.RoleLocked);
        role.EnsureDeletable().Error.ShouldBe(IdentityErrors.RoleLocked);
        role.Update("CatalogManager", "وصف", ["catalog.read", "catalog.write"], Now).IsSuccess.ShouldBeTrue();
        role.PermissionKeys.Count.ShouldBe(2);
    }

    [Fact]
    public void SuperAdmin_PermissionsAreReadOnly_ButDescriptionCanChange()
    {
        var role = AdminRole.Create(AdminRole.SuperAdminName, null, ["a", "b"], isSystem: true, Now);

        role.IsSuperAdmin.ShouldBeTrue();
        role.Update(AdminRole.SuperAdminName, null, ["a"], Now).Error.ShouldBe(IdentityErrors.RoleLocked);
        role.Update(AdminRole.SuperAdminName, "كل الصلاحيات", ["b", "a"], Now).IsSuccess.ShouldBeTrue();
        role.Description.ShouldBe("كل الصلاحيات");
    }

    [Fact]
    public void SyncPermissions_ReportsWhetherTheSetChanged()
    {
        var role = AdminRole.Create("R", null, ["a"], false, Now);

        role.SyncPermissions(["a"]).ShouldBeFalse();
        role.SyncPermissions(["a", "b"]).ShouldBeTrue();
        role.SyncPermissions(["b"]).ShouldBeTrue();
        role.PermissionKeys.ShouldBe(["b"]);
        role.Touch(Now.AddHours(1));
        role.UpdatedAt.ShouldBe(Now.AddHours(1));
    }
}
