using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Serilog.Events;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Application.Abstractions;
using Zebda.Infrastructure.Sms;

namespace Zebda.Api.IntegrationTests.Identity;

/// <summary>AC 26: no tokens or full phone numbers in logs; the OTP code only in the console SMS provider line.</summary>
[Collection(ApiCollection.Name)]
public partial class IdentityLoggingTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string Render(LogEvent e) =>
        e.RenderMessage() + " " + string.Join(" ", e.Properties.Select(p => $"{p.Key}={p.Value}")) + " " + e.Exception;

    [Fact]
    public async Task OtpRequestVerifyRefresh_LogNoSecretsOrPhones_AndTheCodeOnlyInTheConsoleSmsLine()
    {
        await using var host = factory.WithWebHostBuilder(b => b.ConfigureTestServices(services =>
        {
            services.RemoveAll<ISmsSender>();
            services.AddSingleton<ISmsSender, ConsoleSmsSender>();
        }));
        var client = host.CreateClient();
        var marker = factory.Logs.Events.Count;
        var local = IdentityTestHelpers.RandomLocalPhone();
        var e164 = IdentityTestHelpers.ToE164(local);

        var challenge = await (await client.PostAsJsonAsync("/api/v1/auth/otp/request", new { phone = local }, Ct)).JsonAsync();
        var smsLine = factory.Logs.Events.Skip(marker)
            .Single(e => e.Properties.TryGetValue("SourceContext", out var s) && s.ToString().Contains(nameof(ConsoleSmsSender), StringComparison.Ordinal));
        var code = SixDigits().Match(smsLine.Properties["SmsText"].ToString()).Value;
        code.Length.ShouldBe(6);
        smsLine.Properties["MaskedPhone"].ToString().ShouldContain("•••");

        var verify = await client.PostAsJsonAsync("/api/v1/auth/otp/verify", new { challengeId = challenge.GetProperty("challengeId").GetGuid(), code, deviceId = "log-device", platform = "Android" }, Ct);
        verify.StatusCode.ShouldBe(HttpStatusCode.OK);
        var tokens = await verify.JsonAsync();
        var refresh = await client.PostAsJsonAsync("/api/v1/auth/token/refresh", new { refreshToken = tokens.GetProperty("refreshToken").GetString(), deviceId = "log-device" }, Ct);
        refresh.StatusCode.ShouldBe(HttpStatusCode.OK);
        var rotated = await refresh.JsonAsync();

        var secrets = new[]
        {
            tokens.GetProperty("accessToken").GetString()!, tokens.GetProperty("refreshToken").GetString()!,
            rotated.GetProperty("accessToken").GetString()!, rotated.GetProperty("refreshToken").GetString()!,
            e164, local, local[1..],
        };
        var codePattern = new Regex($"(?<![0-9A-Fa-f]){code}(?![0-9A-Fa-f])");
        var events = factory.Logs.Events.Skip(marker).ToList();
        events.ShouldNotBeEmpty();
        foreach (var logEvent in events)
        {
            var text = Render(logEvent);
            foreach (var secret in secrets)
            {
                text.ShouldNotContain(secret);
            }

            if (!ReferenceEquals(logEvent, smsLine))
            {
                codePattern.IsMatch(text).ShouldBeFalse(text);
            }
        }
    }

    [Fact]
    public void ConsoleSmsProvider_IsRejectedInProduction()
    {
        var validator = new SmsOptionsValidator(new FakeHostEnvironment("Production"));

        validator.Validate(null, new SmsOptions { Provider = "Console" }).Failed.ShouldBeTrue();
        validator.Validate(null, new SmsOptions { Provider = "Twilio" }).Failed.ShouldBeTrue();
        new SmsOptionsValidator(new FakeHostEnvironment("Development")).Validate(null, new SmsOptions { Provider = "Console" }).Succeeded.ShouldBeTrue();
    }

    [Fact]
    public async Task ProductionHost_WithTheConsoleProvider_FailsToStart()
    {
        await using var production = new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Production");
            b.UseSetting("ConnectionStrings:Zebda", factory.ConnectionString);
            b.UseSetting("Jwt:SigningKeyPem", ZebdaApiFactory.SigningKeyPem);
            b.UseSetting("Identity:Otp:Pepper", ZebdaApiFactory.OtpPepper);
            b.UseSetting("Sms:Provider", "Console");
        });

        var exception = Should.Throw<Exception>(() => production.Server);
        exception.ToString().ShouldContain("Sms");
    }

    [GeneratedRegex(@"\d{6}")]
    private static partial Regex SixDigits();

    private sealed class FakeHostEnvironment(string name) : Microsoft.Extensions.Hosting.IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;

        public string ApplicationName { get; set; } = "Zebda.Api";

        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;

        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = new Microsoft.Extensions.FileProviders.NullFileProvider();
    }
}
