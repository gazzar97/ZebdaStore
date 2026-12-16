namespace Zebda.Application.Identity.Contracts;

/// <summary>Platform of a device that can receive pushes (mirror of the Identity device platform, by name).</summary>
public enum DevicePlatformKind
{
    Android,
    Ios,
    Web,
}

/// <summary>
/// One device push token of a customer (<c>identity.customer_devices.fcm_token</c>). Declared in Identity's contract
/// because Identity owns the tokens and returns them (P4 B3 <c>IPushTokenDirectory</c>); Notifications sends to them.
/// </summary>
/// <param name="DeviceId">The device row id (logged instead of the token).</param>
/// <param name="Token">The FCM registration token. A secret: never log it.</param>
public sealed record PushTarget(Guid DeviceId, string Token, DevicePlatformKind Platform)
{
    /// <summary>Keeps the token out of <c>ToString()</c> (records print every member).</summary>
    public override string ToString() => $"PushTarget {{ DeviceId = {DeviceId}, Platform = {Platform} }}";
}
