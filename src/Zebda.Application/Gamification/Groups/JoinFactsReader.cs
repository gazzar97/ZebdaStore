using Zebda.Application.Identity.Contracts;
using Zebda.Application.Ordering.Contracts;
using Zebda.Domain.Gamification.Groups;

namespace Zebda.Application.Gamification.Groups;

/// <summary>What is known about a person who creates or joins a group.</summary>
internal sealed class JoinFactsReader(IDeviceSignals devices, ICustomerOrderHistory orders)
{
    public async Task<JoinFacts> ReadAsync(Guid customerId, Guid sessionId, string? ip, CancellationToken cancellationToken)
    {
        var device = await devices.GetSessionDeviceAsync(customerId, sessionId, cancellationToken);

        // From the orders themselves: Identity's own flag is set by an event that can be late.
        var withDelivered = await orders.GetCustomersWithDeliveredOrderAsync([customerId], cancellationToken);
        return new JoinFacts(
            device.Platform == DevicePlatformKind.Web ? JoinChannel.Web : JoinChannel.App,
            !withDelivered.Contains(customerId),
            device.DeviceHash,
            string.IsNullOrWhiteSpace(ip) ? null : ip);
    }
}
