using Zebda.Domain.Common;

namespace Zebda.Domain.Identity;

/// <summary>An app instance a customer signed in from (<c>customer_devices</c>).</summary>
public sealed class CustomerDevice : Entity
{
    private CustomerDevice()
    {
    }

    internal CustomerDevice(Guid customerId, byte[] deviceIdHash, DevicePlatform platform, DateTimeOffset now)
    {
        CustomerId = customerId;
        DeviceIdHash = deviceIdHash;
        Platform = platform;
        LastSeenAt = now;
        CreatedAt = now;
    }

    public Guid CustomerId { get; private set; }

    /// <summary>SHA-256 of the app-instance id (fraud checks across accounts).</summary>
    [AuditIgnore]
    public byte[] DeviceIdHash { get; private set; } = [];

    public DevicePlatform Platform { get; internal set; }

    public string? FcmToken { get; internal set; }

    public DateTimeOffset LastSeenAt { get; internal set; }

    public DateTimeOffset CreatedAt { get; private set; }
}
