namespace Zebda.Domain.Identity;

/// <summary>Stored as text (<c>customers.status</c>).</summary>
public enum CustomerStatus
{
    Active,
    Blocked,
    PendingDeletion,
    Deleted,
}

/// <summary>Stored as text (<c>customers.signup_channel</c>).</summary>
public enum SignupChannel
{
    App,
    Web,
}

/// <summary>Stored as text (<c>customer_devices.platform</c>); <see cref="Ios"/> is stored as <c>iOS</c>.</summary>
public enum DevicePlatform
{
    Android,
    Ios,
    Web,
}
