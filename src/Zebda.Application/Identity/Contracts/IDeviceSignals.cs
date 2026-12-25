namespace Zebda.Application.Identity.Contracts;

/// <summary>The phone or browser of a session.</summary>
/// <param name="DeviceHash">Lower-case hex of <c>customer_devices.device_id_hash</c>; <c>null</c> when the session or its device id is unknown.</param>
public sealed record SessionDevice(string? DeviceHash, DevicePlatformKind? Platform);

/// <summary>What the fraud checks of group orders may know about devices (08 §4.3). Personal data: never logged, never shown to customers.</summary>
public interface IDeviceSignals
{
    /// <param name="sessionId">The <c>sid</c> claim of the access token.</param>
    Task<SessionDevice> GetSessionDeviceAsync(Guid customerId, Guid sessionId, CancellationToken cancellationToken);

    /// <summary>The customers seen on each device later than <paramref name="since"/>, by <c>customer_devices.last_seen_at</c>.</summary>
    /// <param name="deviceHashes">As in <see cref="SessionDevice.DeviceHash"/>.</param>
    /// <returns>Only devices on which somebody was seen.</returns>
    Task<IReadOnlyDictionary<string, IReadOnlySet<Guid>>> GetCustomersAsync(IReadOnlyCollection<string> deviceHashes, DateTimeOffset since, CancellationToken cancellationToken);
}
