namespace Zebda.Application.Identity.Contracts;

/// <summary>The phone or browser of a session.</summary>
/// <param name="DeviceHash">Lower-case hex of <c>customer_devices.device_id_hash</c>; <c>null</c> when the session or its device id is unknown.</param>
public sealed record SessionDevice(string? DeviceHash, DevicePlatformKind? Platform);

/// <summary>What the fraud checks of group orders may know about devices (08 §4.3). Personal data: never logged, never shown to customers.</summary>
public interface IDeviceSignals
{
    /// <param name="sessionId">The <c>sid</c> claim of the access token.</param>
    Task<SessionDevice> GetSessionDeviceAsync(Guid customerId, Guid sessionId, CancellationToken cancellationToken);
}
