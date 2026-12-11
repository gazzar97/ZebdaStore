using System.Net;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Zebda.Api.IntegrationTests.Infrastructure;

namespace Zebda.Api.IntegrationTests.Identity;

/// <summary>
/// S4: outside Development/Testing the API refuses to start without a valid ES256 key and OTP pepper. "Staging" is
/// used because Production also rejects the console SMS provider, which would hide the secret checks.
/// </summary>
[Collection(ApiCollection.Name)]
public class IdentitySecretsStartupTests(ZebdaApiFactory factory)
{
    private static readonly string ShortPepper = Convert.ToBase64String(RandomNumberGenerator.GetBytes(16));

    private static string P384Pem()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP384);
        return key.ExportPkcs8PrivateKeyPem();
    }

    public static TheoryData<string, string, string, string> InvalidSecrets => new()
    {
        { "missing key", string.Empty, ZebdaApiFactory.OtpPepper, "Jwt:SigningKeyPem is required" },
        { "garbage key", "not a pem", ZebdaApiFactory.OtpPepper, "Jwt:SigningKeyPem is not a valid P-256" },
        { "P-384 key", P384Pem(), ZebdaApiFactory.OtpPepper, "Jwt:SigningKeyPem is not a valid P-256" },
        { "missing pepper", ZebdaApiFactory.SigningKeyPem, string.Empty, "Identity:Otp:Pepper is required" },
        { "short pepper", ZebdaApiFactory.SigningKeyPem, ShortPepper, "Identity:Otp:Pepper must be base64 of at least 32 bytes" },
        { "non-base64 pepper", ZebdaApiFactory.SigningKeyPem, new string('x', 50) + "!", "Identity:Otp:Pepper must be base64" },
    };

    private WebApplicationFactory<Program> StagingHost(string pem, string pepper) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Staging");
            b.UseSetting("ConnectionStrings:Zebda", factory.ConnectionString);
            b.UseSetting("Hangfire:ServerEnabled", "false");
            b.UseSetting("Jwt:SigningKeyPem", pem);
            b.UseSetting("Identity:Otp:Pepper", pepper);
        });

    [Theory]
    [MemberData(nameof(InvalidSecrets))]
    public async Task StagingHost_WithAMissingOrInvalidSecret_FailsToStart(string because, string pem, string pepper, string expected)
    {
        await using var host = StagingHost(pem, pepper);

        var exception = Should.Throw<Exception>(() => host.Server, because);
        exception.ToString().ShouldContain(expected);
    }

    [Fact]
    public async Task StagingHost_WithValidSecrets_Starts()
    {
        await using var host = StagingHost(ZebdaApiFactory.SigningKeyPem, ZebdaApiFactory.OtpPepper);

        var response = await host.CreateClient().GetAsync("/health/live", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
