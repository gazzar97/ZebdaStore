namespace Zebda.Application.Identity.Contracts;

/// <summary>A customer's account status as other modules see it (mirrors <c>customers.status</c>).</summary>
public enum CustomerAccountStatus
{
    Active,
    Blocked,
    PendingDeletion,
    Deleted,
}

/// <summary>The chosen address of a customer, copied into the order (05 §3.5).</summary>
public sealed record OrderAddressSnapshot(
    string Label,
    string Governorate,
    string CityArea,
    string Street,
    string? Building,
    string? Floor,
    string? Apartment,
    string? Landmark,
    decimal? Latitude,
    decimal? Longitude);

/// <summary>What checkout needs about the locked customer; <see cref="Address"/> is <c>null</c> when the id is not one of their addresses.</summary>
public sealed record CheckoutCustomer(CustomerAccountStatus Status, string FullName, string PhoneE164, OrderAddressSnapshot? Address);

/// <summary>The first lock of checkout (05 §4 rule 9).</summary>
public interface ICheckoutCustomerLock
{
    /// <summary>
    /// <b>Caller's transaction</b>: <c>SELECT … FROM identity.customers WHERE id = @id FOR UPDATE</c>, then reads the
    /// customer's address <paramref name="addressId"/>. <c>null</c> = no such customer.
    /// </summary>
    Task<CheckoutCustomer?> LockForCheckoutAsync(Guid customerId, Guid addressId, CancellationToken cancellationToken);
}
