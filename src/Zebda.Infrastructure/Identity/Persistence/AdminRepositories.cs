using Microsoft.EntityFrameworkCore;
using Zebda.Application.Identity.Abstractions;
using Zebda.Application.Identity.Contracts;
using Zebda.Domain.Identity;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Identity.Persistence;

internal sealed class AdminUserRepository(ZebdaDbContext dbContext) : IAdminUserRepository
{
    public void Add(AdminUser adminUser) => dbContext.AdminUsers.Add(adminUser);

    public async Task<AdminUser?> GetByIdAsync(Guid id, bool forUpdate, CancellationToken cancellationToken)
    {
        if (forUpdate)
        {
            await dbContext.Database.ExecuteSqlAsync($"SELECT 1 FROM identity.admin_users WHERE id = {id} FOR UPDATE", cancellationToken);
        }

        return await dbContext.AdminUsers.Include(a => a.Roles).FirstOrDefaultAsync(a => a.Id == id, cancellationToken);
    }

    public async Task<AdminUser?> GetByEmailAsync(string normalizedEmail, bool forUpdate, CancellationToken cancellationToken)
    {
        if (forUpdate)
        {
            await dbContext.Database.ExecuteSqlAsync($"SELECT 1 FROM identity.admin_users WHERE email = {normalizedEmail} FOR UPDATE", cancellationToken);
        }

        return await dbContext.AdminUsers.Include(a => a.Roles).FirstOrDefaultAsync(a => a.Email == normalizedEmail, cancellationToken);
    }

    public async Task<AdminAccess?> GetAccessAsync(Guid id, CancellationToken cancellationToken)
    {
        var row = await dbContext.AdminUsers.AsNoTracking()
            .Where(a => a.Id == id)
            .Select(a => new { a.IsActive, a.MustChangePassword })
            .FirstOrDefaultAsync(cancellationToken);
        return row is null ? null : new AdminAccess(row.IsActive, row.MustChangePassword);
    }

    public Task<bool> EmailExistsAsync(string normalizedEmail, CancellationToken cancellationToken) =>
        dbContext.AdminUsers.AnyAsync(a => a.Email == normalizedEmail, cancellationToken);

    public Task<bool> AnyAsync(CancellationToken cancellationToken) => dbContext.AdminUsers.AnyAsync(cancellationToken);

    public async Task<IReadOnlyCollection<string>> GetPermissionsAsync(Guid adminUserId, CancellationToken cancellationToken) =>
        await (from userRole in dbContext.AdminUserRoles
               join permission in dbContext.AdminRolePermissions on userRole.RoleId equals permission.RoleId
               where userRole.AdminUserId == adminUserId
               select permission.Permission)
            .Distinct()
            .ToListAsync(cancellationToken);

    public Task<int> CountActiveManagersAsync(CancellationToken cancellationToken) =>
        dbContext.AdminUsers
            .Where(a => a.IsActive && dbContext.AdminUserRoles.Any(ur => ur.AdminUserId == a.Id &&
                dbContext.AdminRolePermissions.Any(p => p.RoleId == ur.RoleId && p.Permission == Permissions.AdminsManage)))
            .CountAsync(cancellationToken);

    public uint GetVersion(AdminUser adminUser) => (uint)dbContext.Entry(adminUser).Property(RowVersion.PropertyName).CurrentValue!;

    public void SetExpectedVersion(AdminUser adminUser, uint version)
    {
        var entry = dbContext.Entry(adminUser);
        entry.Property(RowVersion.PropertyName).OriginalValue = version;

        // Always write the row so the version is checked and bumped, even for a role-only change.
        entry.Property(a => a.UpdatedAt).IsModified = true;
    }
}

internal sealed class AdminRoleRepository(ZebdaDbContext dbContext) : IAdminRoleRepository
{
    public void Add(AdminRole role) => dbContext.AdminRoles.Add(role);

    public void Remove(AdminRole role) => dbContext.AdminRoles.Remove(role);

    public Task<AdminRole?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.AdminRoles.Include(r => r.Permissions).FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

    public async Task<IReadOnlyList<AdminRole>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        return await dbContext.AdminRoles.Include(r => r.Permissions).Where(r => ids.Contains(r.Id)).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AdminRole>> GetAllAsync(CancellationToken cancellationToken) =>
        await dbContext.AdminRoles.AsNoTracking().Include(r => r.Permissions).ToListAsync(cancellationToken);

    public Task<bool> NameExistsAsync(string name, Guid? exceptRoleId, CancellationToken cancellationToken)
    {
        var lowered = name.ToLowerInvariant();
        return dbContext.AdminRoles.AnyAsync(r => r.Name.ToLower() == lowered && (exceptRoleId == null || r.Id != exceptRoleId), cancellationToken);
    }

    public Task<int> CountUsersAsync(Guid roleId, CancellationToken cancellationToken) =>
        dbContext.AdminUserRoles.CountAsync(r => r.RoleId == roleId, cancellationToken);

    public uint GetVersion(AdminRole role) => (uint)dbContext.Entry(role).Property(RowVersion.PropertyName).CurrentValue!;

    public void SetExpectedVersion(AdminRole role, uint version)
    {
        var entry = dbContext.Entry(role);
        entry.Property(RowVersion.PropertyName).OriginalValue = version;
        entry.Property(r => r.UpdatedAt).IsModified = true;
    }
}

internal sealed class AdminRefreshTokenRepository(ZebdaDbContext dbContext) : IAdminRefreshTokenRepository
{
    public void Add(AdminRefreshToken token) => dbContext.AdminRefreshTokens.Add(token);

    public async Task<AdminRefreshToken?> GetByHashForUpdateAsync(byte[] tokenHash, CancellationToken cancellationToken)
    {
        await dbContext.Database.ExecuteSqlAsync($"SELECT 1 FROM identity.admin_refresh_tokens WHERE token_hash = {tokenHash} FOR UPDATE", cancellationToken);
        return await dbContext.AdminRefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == tokenHash, cancellationToken);
    }

    public Task RevokeFamilyAsync(Guid adminUserId, Guid familyId, DateTimeOffset now, CancellationToken cancellationToken) =>
        dbContext.AdminRefreshTokens
            .Where(t => t.AdminUserId == adminUserId && t.FamilyId == familyId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), cancellationToken);

    public Task RevokeAllAsync(Guid adminUserId, Guid? exceptFamilyId, DateTimeOffset now, CancellationToken cancellationToken) =>
        dbContext.AdminRefreshTokens
            .Where(t => t.AdminUserId == adminUserId && t.RevokedAt == null && (exceptFamilyId == null || t.FamilyId != exceptFamilyId))
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), cancellationToken);
}
