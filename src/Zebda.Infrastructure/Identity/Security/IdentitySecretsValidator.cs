using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Zebda.Application.Identity;

namespace Zebda.Infrastructure.Identity.Security;

/// <summary>Start-up validation of the JWT key and OTP pepper (required outside Development/Testing, well-formed when set).</summary>
internal sealed class IdentitySecretsValidator(IHostEnvironment environment) : IValidateOptions<JwtOptions>, IValidateOptions<OtpOptions>
{
    public ValidateOptionsResult Validate(string? name, JwtOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.SigningKeyPem))
        {
            return Secrets.EphemeralAllowed(environment)
                ? ValidateOptionsResult.Success
                : ValidateOptionsResult.Fail("Jwt:SigningKeyPem is required outside Development/Testing.");
        }

        try
        {
            using var key = JwtSigningKeyProvider.Load(options.SigningKeyPem);
            return ValidateOptionsResult.Success;
        }
        catch (Exception ex) when (ex is ArgumentException or System.Security.Cryptography.CryptographicException or InvalidOperationException)
        {
            return ValidateOptionsResult.Fail("Jwt:SigningKeyPem is not a valid P-256 private key PEM.");
        }
    }

    public ValidateOptionsResult Validate(string? name, OtpOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.Pepper))
        {
            return Secrets.EphemeralAllowed(environment)
                ? ValidateOptionsResult.Success
                : ValidateOptionsResult.Fail("Identity:Otp:Pepper is required outside Development/Testing.");
        }

        var buffer = new byte[options.Pepper.Length];
        return Convert.TryFromBase64String(options.Pepper, buffer, out var length) && length >= OtpHasher.MinPepperBytes
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail($"Identity:Otp:Pepper must be base64 of at least {OtpHasher.MinPepperBytes} bytes.");
    }
}
