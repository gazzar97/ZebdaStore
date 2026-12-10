using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zebda.Domain.Identity;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Identity.Persistence;

/// <summary>Row version mapped to PostgreSQL's <c>xmin</c> system column (admin <c>ETag</c>s, docs/05 §1).</summary>
internal static class RowVersion
{
    public const string PropertyName = "xmin";

    public static void MapXmin<T>(this EntityTypeBuilder<T> builder)
        where T : class =>
        builder.Property<uint>(PropertyName).IsRowVersion();
}

internal sealed class AdminUserConfiguration : IEntityTypeConfiguration<AdminUser>
{
    public void Configure(EntityTypeBuilder<AdminUser> builder)
    {
        builder.ToTable("admin_users", Schemas.Identity);
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.Property(a => a.Email).IsRequired();
        builder.HasIndex(a => a.Email).IsUnique();
        builder.Property(a => a.FullName).IsRequired();
        builder.Property(a => a.PasswordHash).IsRequired();
        builder.Property(a => a.FailedLoginCount).HasDefaultValue(0);
        builder.MapXmin();

        builder.HasMany(a => a.Roles).WithOne().HasForeignKey(r => r.AdminUserId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(a => a.Roles).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class AdminRoleConfiguration : IEntityTypeConfiguration<AdminRole>
{
    public void Configure(EntityTypeBuilder<AdminRole> builder)
    {
        builder.ToTable("admin_roles", Schemas.Identity);
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.Name).IsRequired();

        // Unique ignoring case: expression index ux_admin_roles_name_lower on lower(name), created in the
        // AddIdentity migration (EF cannot model it); NameExistsAsync is the friendly pre-check.
        builder.MapXmin();

        builder.HasMany(r => r.Permissions).WithOne().HasForeignKey(p => p.RoleId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(r => r.Permissions).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Ignore(r => r.IsSuperAdmin);
        builder.Ignore(r => r.PermissionKeys);
    }
}

internal sealed class AdminRolePermissionConfiguration : IEntityTypeConfiguration<AdminRolePermission>
{
    public void Configure(EntityTypeBuilder<AdminRolePermission> builder)
    {
        builder.ToTable("admin_role_permissions", Schemas.Identity);
        builder.HasKey(p => new { p.RoleId, p.Permission });
        builder.Property(p => p.Permission).IsRequired();
    }
}

internal sealed class AdminUserRoleConfiguration : IEntityTypeConfiguration<AdminUserRole>
{
    public void Configure(EntityTypeBuilder<AdminUserRole> builder)
    {
        builder.ToTable("admin_user_roles", Schemas.Identity);
        builder.HasKey(r => new { r.AdminUserId, r.RoleId });
        builder.HasIndex(r => r.RoleId);
        builder.HasOne<AdminRole>().WithMany().HasForeignKey(r => r.RoleId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class AdminRefreshTokenConfiguration : IEntityTypeConfiguration<AdminRefreshToken>
{
    public void Configure(EntityTypeBuilder<AdminRefreshToken> builder)
    {
        builder.ToTable("admin_refresh_tokens", Schemas.Identity);
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedNever();
        builder.Property(t => t.TokenHash).IsRequired();
        builder.HasIndex(t => t.TokenHash).IsUnique();
        builder.HasIndex(t => t.FamilyId);
        builder.HasIndex(t => t.AdminUserId);
        builder.HasOne<AdminUser>().WithMany().HasForeignKey(t => t.AdminUserId).OnDelete(DeleteBehavior.Cascade);
        builder.Ignore(t => t.WasRotated);
    }
}
