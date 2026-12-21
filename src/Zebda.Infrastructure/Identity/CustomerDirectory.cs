using Microsoft.EntityFrameworkCore;
using Zebda.Application.Identity.Contracts;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Identity;

/// <summary><see cref="ICustomerDirectory"/>: one primary-key lookup.</summary>
internal sealed class CustomerDirectory(ZebdaDbContext dbContext) : ICustomerDirectory
{
    public Task<bool> ExistsAsync(Guid customerId, CancellationToken cancellationToken) =>
        dbContext.Customers.AsNoTracking().AnyAsync(c => c.Id == customerId, cancellationToken);
}
