using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Zebda.Application.Identity;
using Zebda.Application.Identity.Abstractions;

namespace Zebda.Infrastructure.Identity.Security;

internal sealed class OtpCodeGenerator : IOtpCodeGenerator
{
    public string Generate() => RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6", System.Globalization.CultureInfo.InvariantCulture);
}

internal sealed class RefreshTokenGenerator : IRefreshTokenGenerator
{
    public string Generate() => Base64Url.Encode(RandomNumberGenerator.GetBytes(32));

    private static class Base64Url
    {
        public static string Encode(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}

internal sealed class Sha256TokenHasher : ITokenHasher
{
    public byte[] Hash(string value) => SHA256.HashData(Encoding.UTF8.GetBytes(value ?? string.Empty));
}

/// <summary>HMAC-SHA256 of OTP codes with the pepper <c>Identity:Otp:Pepper</c> (ephemeral in Development/Testing when unset).</summary>
internal sealed partial class OtpHasher : IOtpHasher
{
    public const int MinPepperBytes = 32;

    private readonly byte[] _pepper;

    public OtpHasher(IOptions<OtpOptions> options, IHostEnvironment environment, ILogger<OtpHasher> logger)
    {
        var configured = options.Value.Pepper;
        if (string.IsNullOrWhiteSpace(configured))
        {
            if (!Secrets.EphemeralAllowed(environment))
            {
                throw new InvalidOperationException("Identity:Otp:Pepper is required outside Development/Testing.");
            }

            _pepper = RandomNumberGenerator.GetBytes(MinPepperBytes);
            LogEphemeralPepper(logger);
        }
        else
        {
            _pepper = Convert.FromBase64String(configured);
        }
    }

    public byte[] Hash(string code) => HMACSHA256.HashData(_pepper, Encoding.UTF8.GetBytes(code));

    [LoggerMessage(Level = LogLevel.Warning, Message = "Identity:Otp:Pepper is not set; using an ephemeral pepper")]
    private static partial void LogEphemeralPepper(ILogger logger);
}
