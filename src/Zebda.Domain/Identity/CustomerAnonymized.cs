using Zebda.Domain.Common;

namespace Zebda.Domain.Identity;

/// <summary>Raised when a customer's personal data has been anonymised (docs/05 §5); other modules anonymise their snapshots.</summary>
public sealed record CustomerAnonymized(Guid CustomerId) : IDomainEvent;
