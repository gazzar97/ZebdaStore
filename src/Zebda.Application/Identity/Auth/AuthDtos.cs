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

/// <summary>The signed-in customer in a token response.</summary>
public sealed record AuthCustomer(Guid Id, string? FullName, bool ProfileComplete, bool IsNew);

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
