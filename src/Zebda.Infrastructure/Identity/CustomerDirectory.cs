using Microsoft.EntityFrameworkCore;
using Zebda.Application.Identity.Contracts;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Identity;

/// <summary><see cref="ICustomerDirectory"/>: one primary-key lookup per call.</summary>
internal sealed class CustomerDirectory(ZebdaDbContext dbContext) : ICustomerDirectory
{
    public Task<bool> ExistsAsync(Guid customerId, CancellationToken cancellationToken) =>
        dbContext.Customers.AsNoTracking().AnyAsync(c => c.Id == customerId, cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, CustomerSummary>> GetSummariesAsync(IReadOnlyCollection<Guid> customerIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(customerIds);
        if (customerIds.Count == 0)
        {
            return new Dictionary<Guid, CustomerSummary>();
        }

        var ids = customerIds.Distinct().ToList();
        var rows = await dbContext.Customers.AsNoTracking()
            .Where(c => ids.Contains(c.Id))
            .Select(c => new { c.Id, c.FullName, c.Status })
            .ToListAsync(cancellationToken);
        return rows.ToDictionary(c => c.Id, c => new CustomerSummary(c.Id, CustomerFirstName.Of(c.FullName), CustomerLock.ToContract(c.Status)));
    }
}
