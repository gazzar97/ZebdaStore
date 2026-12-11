using Microsoft.EntityFrameworkCore;
using Zebda.Application.Identity.Contracts;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Identity;

internal sealed class AdminUserDirectory(ZebdaDbContext dbContext) : IAdminUserDirectory
{
    public async Task<IReadOnlyDictionary<Guid, AdminUserSummary>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        if (ids.Count == 0)
        {
            return new Dictionary<Guid, AdminUserSummary>();
        }

        return await dbContext.AdminUsers.AsNoTracking()
            .Where(a => ids.Contains(a.Id))
            .Select(a => new AdminUserSummary(a.Id, a.Email, a.FullName))
            .ToDictionaryAsync(a => a.Id, cancellationToken);
    }
}
