namespace Zebda.Application.Identity.Contracts;

/// <summary>Customer lookups for other modules' admin views (e.g. <c>GET /admin/customers/{id}/orders</c> in Ordering).</summary>
public interface ICustomerDirectory
{
    /// <summary>Whether a customer with this id exists (any status, anonymised ones included).</summary>
    Task<bool> ExistsAsync(Guid customerId, CancellationToken cancellationToken);
}
