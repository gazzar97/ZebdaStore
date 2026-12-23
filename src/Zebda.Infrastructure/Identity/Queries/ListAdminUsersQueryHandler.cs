using Microsoft.EntityFrameworkCore;
using Zebda.Application.Abstractions;
using Zebda.Application.Common.Paging;
using Zebda.Application.Identity.Admin;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Identity.Queries;

/// <summary><c>GET /admin/admin-users</c>: <c>q</c> matches e-mail or name (case-insensitive), ordered by e-mail.</summary>
internal sealed class ListAdminUsersQueryHandler(ZebdaDbContext dbContext, TimeProvider timeProvider)
    : IQueryHandler<ListAdminUsersQuery, PagedResponse<AdminUserResponse>>
{
    public async Task<PagedResponse<AdminUserResponse>> HandleAsync(ListAdminUsersQuery query, CancellationToken cancellationToken)
    {
        var admins = dbContext.AdminUsers.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.Q))
        {
            var pattern = "%" + EscapeLike(query.Q.Trim()) + "%";
            admins = admins.Where(a => EF.Functions.ILike(a.Email, pattern, "\\") || EF.Functions.ILike(a.FullName, pattern, "\\"));
        }

        if (query.IsActive is { } isActive)
        {
            admins = admins.Where(a => a.IsActive == isActive);
        }

        var total = await admins.CountAsync(cancellationToken);
        var page = Paging.OffsetOf(query.Page, query.PageSize, total) is not { } offset
            ? []
            : await admins
                .Include(a => a.Roles)
                .OrderBy(a => a.Email)
                .Skip(offset)
                .Take(query.PageSize)
                .ToListAsync(cancellationToken);

        var roleIds = page.SelectMany(a => a.Roles.Select(r => r.RoleId)).Distinct().ToList();
        var roles = await dbContext.AdminRoles.AsNoTracking().Where(r => roleIds.Contains(r.Id)).ToListAsync(cancellationToken);
        var now = timeProvider.GetUtcNow();

        return new PagedResponse<AdminUserResponse>(
            page.Select(a => AdminProfileBuilder.ToResponse(a, roles, now)).ToList(),
            query.Page,
            query.PageSize,
            total);
    }

    private static string EscapeLike(string value) =>
        value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("%", "\\%", StringComparison.Ordinal).Replace("_", "\\_", StringComparison.Ordinal);
}
