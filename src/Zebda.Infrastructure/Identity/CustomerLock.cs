using Microsoft.EntityFrameworkCore;
using Zebda.Application.Identity.Contracts;
using Zebda.Domain.Identity;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Identity;

/// <summary><see cref="ICustomerLock"/>; <see cref="CheckoutCustomerLock"/> uses the same statement.</summary>
internal sealed class CustomerLock(ZebdaDbContext dbContext) : ICustomerLock
{
    public async Task<CustomerAccountStatus?> LockAsync(Guid customerId, CancellationToken cancellationToken)
    {
        await LockRowAsync(dbContext, customerId, cancellationToken);

        // Read after the lock, so a concurrent block or DELETE /me is either fully before or after.
        var status = await dbContext.Customers.AsNoTracking()
            .Where(c => c.Id == customerId)
            .Select(c => (CustomerStatus?)c.Status)
            .FirstOrDefaultAsync(cancellationToken);
        return status is { } known ? ToContract(known) : null;
    }

    public static Task LockRowAsync(ZebdaDbContext dbContext, Guid customerId, CancellationToken cancellationToken) =>
        dbContext.Database.CurrentTransaction is null
            ? throw new InvalidOperationException("The customer lock runs inside the caller's transaction.")
            : dbContext.Database.ExecuteSqlAsync($"SELECT 1 FROM identity.customers WHERE id = {customerId} FOR UPDATE", cancellationToken);

    public static CustomerAccountStatus ToContract(CustomerStatus status) => status switch
    {
        CustomerStatus.Active => CustomerAccountStatus.Active,
        CustomerStatus.Blocked => CustomerAccountStatus.Blocked,
        CustomerStatus.PendingDeletion => CustomerAccountStatus.PendingDeletion,
        _ => CustomerAccountStatus.Deleted,
    };
}
