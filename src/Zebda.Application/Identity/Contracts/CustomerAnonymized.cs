using Zebda.Domain.Common;
using Zebda.Domain.Identity;

namespace Zebda.Application.Identity.Contracts;

/// <summary>
/// Integration event (D-052): a customer's personal data has been anonymised by the daily job (05 §5). Ordering rewrites
/// its order snapshots, Notifications deletes the customer's notifications. Outbox <c>type</c>
/// <c>Zebda.Application.Identity.Contracts.CustomerAnonymized</c>.
/// </summary>
public sealed record CustomerAnonymized(Guid CustomerId) : IDomainEvent
{
    /// <summary>The name the customer row now carries.</summary>
    public const string DeletedName = Customer.DeletedFullName;

    /// <summary>The phone tombstone the customer row now carries (05 §3.1), for snapshots in other modules.</summary>
    public static string TombstonePhone(Guid customerId) => Customer.Tombstone(customerId);
}
