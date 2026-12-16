using Microsoft.EntityFrameworkCore;
using Zebda.Application.Identity.Contracts;
using Zebda.Domain.Identity;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Identity;

/// <summary>
/// The first lock of checkout (05 §4 rule 9, D-050): the customer row <c>FOR UPDATE</c> in the caller's transaction,
/// then the address — read after the lock, so a concurrent <c>DELETE /me</c> is either fully before or after.
/// </summary>
internal sealed class CheckoutCustomerLock(ZebdaDbContext dbContext) : ICheckoutCustomerLock
{
    public async Task<CheckoutCustomer?> LockForCheckoutAsync(Guid customerId, Guid addressId, CancellationToken cancellationToken)
    {
        if (dbContext.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("The checkout customer lock runs inside the caller's transaction.");
        }

        await dbContext.Database.ExecuteSqlAsync($"SELECT 1 FROM identity.customers WHERE id = {customerId} FOR UPDATE", cancellationToken);
        var customer = await dbContext.Customers.AsNoTracking()
            .Where(c => c.Id == customerId)
            .Select(c => new { c.Status, c.FullName, c.PhoneE164 })
            .FirstOrDefaultAsync(cancellationToken);
        if (customer is null)
        {
            return null;
        }

        var address = await dbContext.CustomerAddresses.AsNoTracking()
            .Where(a => a.Id == addressId && a.CustomerId == customerId)
            .Select(a => new OrderAddressSnapshot(a.Label, a.Governorate, a.CityArea, a.Street, a.Building, a.Floor, a.Apartment, a.Landmark, a.Latitude, a.Longitude))
            .FirstOrDefaultAsync(cancellationToken);

        return new CheckoutCustomer(
            customer.Status switch
            {
                CustomerStatus.Active => CustomerAccountStatus.Active,
                CustomerStatus.Blocked => CustomerAccountStatus.Blocked,
                CustomerStatus.PendingDeletion => CustomerAccountStatus.PendingDeletion,
                _ => CustomerAccountStatus.Deleted,
            },
            customer.FullName ?? string.Empty,
            customer.PhoneE164,
            address);
    }
}
