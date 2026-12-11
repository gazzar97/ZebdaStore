namespace Zebda.Application.Identity.Contracts;

/// <summary>
/// Implemented by modules that can block <c>DELETE /me</c> (undelivered orders in P4, open groups as organiser in
/// P5). Identity asks every registered implementation; none exist in P1.
/// </summary>
public interface IAccountDeletionBlocker
{
    Task<bool> IsBlockingAsync(Guid customerId, CancellationToken cancellationToken);
}
