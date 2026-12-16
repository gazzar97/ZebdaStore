using System.Text.Json.Serialization;

namespace Zebda.Application.Identity.Auth;

/// <summary>Client platform (docs/06 §1 Enums).</summary>
public enum DevicePlatform
{
    Android,

    [JsonStringEnumMemberName("iOS")]
    Ios,

    Web,
}

/// <param name="Phone">Egyptian mobile number in any accepted format (docs/06 §2.1).</param>
public sealed record RequestOtpRequest(string Phone);

public sealed record RequestOtpResponse(Guid ChallengeId, int ExpiresInSeconds, int ResendAfterSeconds, string MaskedPhone);

/// <param name="Code">6 digits (Arabic-Indic digits accepted).</param>
/// <param name="DeviceId">App-instance id, 1–100 characters.</param>
public sealed record VerifyOtpRequest(Guid ChallengeId, string Code, string DeviceId, DevicePlatform Platform);

public sealed record RefreshTokenRequest(string RefreshToken, string DeviceId);

/// <param name="Phone">Egyptian mobile number in any accepted format (docs/06 §2.1).</param>
public sealed record LoginOptionsRequest(string Phone);

/// <param name="PasswordSet"><c>true</c> when a customer with this phone exists and has a password (D-055).</param>
public sealed record LoginOptionsResponse(bool PasswordSet);

/// <param name="Phone">Egyptian mobile number in any accepted format.</param>
/// <param name="Password">Used as sent (not trimmed); Arabic-Indic digits are compared as ASCII; at most 128 characters.</param>
/// <param name="DeviceId">App-instance id, 1–100 characters.</param>
public sealed record PasswordLoginRequest(string Phone, string Password, string DeviceId, DevicePlatform Platform);

/// <summary>The signed-in customer in a token response.</summary>
/// <param name="PasswordSet">Whether the customer has a password; <c>false</c> → the app asks for one (D-055).</param>
public sealed record AuthCustomer(Guid Id, string? FullName, bool ProfileComplete, bool IsNew, bool PasswordSet);

public sealed record CustomerAuthResponse(
    string AccessToken,
    DateTime AccessTokenExpiresAt,
    string RefreshToken,
    DateTime RefreshTokenExpiresAt,
    AuthCustomer Customer);

/// <summary>Logout of the calling session (<c>sid</c> claim).</summary>
public sealed record LogoutCommand(Guid CustomerId, Guid SessionId);

/// <summary><see cref="RequestOtpRequest"/> plus the caller's IP.</summary>
public sealed record RequestOtpCommand(string Phone, string? Ip);
