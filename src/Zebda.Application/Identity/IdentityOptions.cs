using System.ComponentModel.DataAnnotations;

namespace Zebda.Application.Identity;

/// <summary>
/// OTP configuration (section <c>Identity:Otp</c>). From P3 (D-046) the limits here are only the <b>defaults</b> of the
/// admin-editable setting <c>app_settings.otp</c>, read through <c>Platform.Contracts.IAppSettings</c>; the pepper stays here.
/// </summary>
public sealed class OtpOptions
{
    public const string SectionName = "Identity:Otp";

    /// <summary>Base64 HMAC pepper (≥ 32 bytes). Required outside Development/Testing.</summary>
    public string? Pepper { get; set; }

    [Range(30, 3600)]
    public int TtlSeconds { get; set; } = 300;

    [Range(1, 20)]
    public int MaxAttempts { get; set; } = 5;

    [Range(0, 3600)]
    public int ResendSeconds { get; set; } = 60;

    [Range(1, 100)]
    public int MaxPerHour { get; set; } = 5;
}

/// <summary>Admin lockout (section <c>Identity:AdminLockout</c>).</summary>
public sealed class AdminLockoutOptions
{
    public const string SectionName = "Identity:AdminLockout";

    [Range(1, 100)]
    public int MaxFailures { get; set; } = 5;

    [Range(1, 1440)]
    public int Minutes { get; set; } = 15;
}

/// <summary>Customer password lockout and reset window (section <c>Identity:CustomerPassword</c>, D-055).</summary>
public sealed class CustomerPasswordOptions
{
    public const string SectionName = "Identity:CustomerPassword";

    [Range(1, 100)]
    public int MaxFailures { get; set; } = 5;

    [Range(1, 1440)]
    public int LockoutMinutes { get; set; } = 15;

    /// <summary>How long after an OTP sign-in <c>PUT /me/password</c> accepts a new password without the current one.</summary>
    [Range(1, 60)]
    public int OtpFreshMinutes { get; set; } = 10;
}

/// <summary>JWT and refresh-token settings (section <c>Jwt</c>, D-031).</summary>
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    [Required]
    public string Issuer { get; set; } = "zebda-api";

    /// <summary>ES256 private key (PKCS#8 PEM). Required outside Development/Testing.</summary>
    public string? SigningKeyPem { get; set; }

    [Required]
    public string SigningKeyId { get; set; } = "zebda-1";

    [Range(1, 60)]
    public int AccessTokenMinutes { get; set; } = 15;

    [Range(1, 365)]
    public int CustomerRefreshTokenDays { get; set; } = 30;

    [Range(1, 1440)]
    public int AdminRefreshIdleMinutes { get; set; } = 30;

    [Range(1, 72)]
    public int AdminSessionHours { get; set; } = 12;
}
