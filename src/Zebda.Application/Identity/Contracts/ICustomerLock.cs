namespace Zebda.Application.Identity.Contracts;

/// <summary>The first lock of every command that must not run twice at once for one customer (05 §4 rule 9).</summary>
public interface ICustomerLock
{
    /// <summary><b>Caller's transaction</b>: the customer row <c>FOR UPDATE</c>, then its status; <c>null</c> = no such customer.</summary>
    Task<CustomerAccountStatus?> LockAsync(Guid customerId, CancellationToken cancellationToken);
}
