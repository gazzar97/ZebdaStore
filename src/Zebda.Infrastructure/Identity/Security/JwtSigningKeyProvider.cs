using System.Security.Cryptography;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Zebda.Application.Identity;

namespace Zebda.Infrastructure.Identity.Security;

/// <summary>
/// The ES256 (P-256) key used to sign and validate JWTs (D-031). Loaded from <c>Jwt:SigningKeyPem</c>; in
/// Development/Testing an ephemeral key is generated when none is configured (tokens die on restart).
/// </summary>
public sealed partial class JwtSigningKeyProvider : IDisposable
{
    private readonly ECDsa _ecdsa;

    public JwtSigningKeyProvider(IOptions<JwtOptions> options, IHostEnvironment environment, ILogger<JwtSigningKeyProvider> logger)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(logger);

        var settings = options.Value;
        if (string.IsNullOrWhiteSpace(settings.SigningKeyPem))
        {
            if (!Secrets.EphemeralAllowed(environment))
            {
                throw new InvalidOperationException("Jwt:SigningKeyPem is required outside Development/Testing.");
            }

            _ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            LogEphemeralKey(logger);
        }
        else
        {
            _ecdsa = Load(settings.SigningKeyPem);
        }

        // A private CryptoProviderFactory: the shared default caches signature providers by key thumbprint, which
        // would keep using this ECDsa after Dispose if another provider instance with the same PEM exists.
        Key = new ECDsaSecurityKey(_ecdsa) { KeyId = settings.SigningKeyId, CryptoProviderFactory = new CryptoProviderFactory() };
        SigningCredentials = new SigningCredentials(Key, SecurityAlgorithms.EcdsaSha256);
    }

    public ECDsaSecurityKey Key { get; }

    public SigningCredentials SigningCredentials { get; }

    /// <summary>Parses a PKCS#8 (or SEC1) PEM and checks that it is a P-256 key.</summary>
    public static ECDsa Load(string pem)
    {
        var ecdsa = ECDsa.Create();
        try
        {
            ecdsa.ImportFromPem(pem);
            if (ecdsa.KeySize != 256)
            {
                throw new InvalidOperationException("Jwt:SigningKeyPem must be a P-256 (ES256) key.");
            }

            return ecdsa;
        }
        catch
        {
            ecdsa.Dispose();
            throw;
        }
    }

    public void Dispose() => _ecdsa.Dispose();

    [LoggerMessage(Level = LogLevel.Warning, Message = "Jwt:SigningKeyPem is not set; using an ephemeral ES256 key (tokens are invalid after restart)")]
    private static partial void LogEphemeralKey(ILogger logger);
}
