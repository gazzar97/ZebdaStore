namespace Zebda.Application.Identity.Contracts;

/// <summary>What people in the same group may know about a customer, and whether the account can be used.</summary>
/// <param name="FirstName">By <see cref="CustomerFirstName"/>; empty when the profile has no name, or a phone number in its place.</param>
public sealed record CustomerSummary(Guid CustomerId, string FirstName, CustomerAccountStatus Status);

/// <summary>Customer lookups for other modules (admin views, group orders).</summary>
public interface ICustomerDirectory
{
    /// <summary>Whether a customer with this id exists (any status, anonymised ones included).</summary>
    Task<bool> ExistsAsync(Guid customerId, CancellationToken cancellationToken);

    /// <returns>Known ids only, in any status.</returns>
    Task<IReadOnlyDictionary<Guid, CustomerSummary>> GetSummariesAsync(IReadOnlyCollection<Guid> customerIds, CancellationToken cancellationToken);
}
