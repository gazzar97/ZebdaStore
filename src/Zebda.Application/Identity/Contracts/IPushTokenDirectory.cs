namespace Zebda.Application.Identity.Contracts;

/// <summary>
/// The push tokens of customers' devices (<c>identity.customer_devices.fcm_token</c>, 04 §4.10). Identity owns them;
/// Notifications reads and prunes them only through this contract.
/// </summary>
public interface IPushTokenDirectory
{
    /// <summary>The customer's devices that have a push token (rows with <c>fcm_token</c> not null), oldest device first.</summary>
    Task<IReadOnlyList<PushTarget>> GetTokensAsync(Guid customerId, CancellationToken cancellationToken);

    /// <summary>
    /// Clears <c>fcm_token</c> on every device row that carries <paramref name="token"/> (the push service reported it
    /// invalid). Runs as its own statement; a token that is no longer stored is a no-op.
    /// </summary>
    Task RemoveTokenAsync(string token, CancellationToken cancellationToken);
}
