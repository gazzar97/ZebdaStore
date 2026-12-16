using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Infrastructure.Notifications;

namespace Zebda.Api.IntegrationTests.Notifications;

/// <summary>P4 Part B AC 7: push provider and retention settings are validated at start-up (same rule as SMS).</summary>
[Collection(ApiCollection.Name)]
public class NotificationsOptionsValidationTests(ZebdaApiFactory factory)
{
    private static NotificationsOptions Options(string provider = PushOptions.ConsoleProvider, string? projectId = null, string? json = null, int timeout = 10, int retention = 90) => new()
    {
        Push = new PushOptions { Provider = provider, Fcm = new FcmOptions { ProjectId = projectId, ServiceAccountJson = json, TimeoutSeconds = timeout } },
        RetentionDays = retention,
    };

    private static ValidateOptionsResult Validate(string environment, NotificationsOptions options) =>
        new NotificationsOptionsValidator(new FakeHostEnvironment(environment)).Validate(null, options);

    [Fact]
    public void Defaults_AreConsole_10Seconds_90Days()
    {
        var options = new NotificationsOptions();

        options.Push.Provider.ShouldBe("Console");
        options.Push.Fcm.TimeoutSeconds.ShouldBe(10);
        options.RetentionDays.ShouldBe(90);
        Validate("Development", options).Succeeded.ShouldBeTrue();
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Testing")]
    public void Console_IsAllowedOutsideProduction(string environment) =>
        Validate(environment, Options()).Succeeded.ShouldBeTrue();

    [Fact]
    public void Console_FailsInProduction()
    {
        var result = Validate("Production", Options());

        result.Failed.ShouldBeTrue();
        result.FailureMessage!.ShouldContain("'Console' must not be used in Production");
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Development")]
    public void Fcm_WithBothValues_IsValid(string environment) =>
        Validate(environment, Options("fcm", "zebda-dev", "{\"type\":\"service_account\"}")).Succeeded.ShouldBeTrue();

    [Theory]
    [InlineData(null, "{}")]
    [InlineData("zebda-dev", null)]
    [InlineData(" ", "{}")]
    [InlineData("zebda-dev", "")]
    public void Fcm_WithoutProjectIdOrJson_Fails(string? projectId, string? json)
    {
        var result = Validate("Production", Options("Fcm", projectId, json));

        result.Failed.ShouldBeTrue();
        result.FailureMessage!.ShouldContain("needs Notifications:Push:Fcm:ProjectId and Notifications:Push:Fcm:ServiceAccountJson");
    }

    [Theory]
    [InlineData("Apns")]
    [InlineData("")]
    public void UnknownProvider_Fails(string provider) =>
        Validate("Development", Options(provider)).FailureMessage!.ShouldContain("is not supported");

    [Theory]
    [InlineData(0, 90, "TimeoutSeconds")]
    [InlineData(61, 90, "TimeoutSeconds")]
    [InlineData(10, 6, "RetentionDays")]
    [InlineData(10, 3651, "RetentionDays")]
    public void Ranges_AreEnforced(int timeout, int retention, string setting) =>
        Validate("Development", Options(timeout: timeout, retention: retention)).FailureMessage!.ShouldContain(setting);

    [Theory]
    [InlineData(1, 7)]
    [InlineData(60, 3650)]
    public void RangeBounds_AreValid(int timeout, int retention) =>
        Validate("Development", Options(timeout: timeout, retention: retention)).Succeeded.ShouldBeTrue();

    [Fact]
    public void ApiHost_BindsTheSection_AndDefaultsToConsoleInDevelopment()
    {
        var options = factory.Services.GetRequiredService<IOptions<NotificationsOptions>>().Value;

        options.Push.Provider.ShouldBe("Console");
        options.Push.Fcm.TimeoutSeconds.ShouldBe(10);
        options.RetentionDays.ShouldBe(90);
    }

    [Theory]
    [InlineData("Fcm", null, "needs Notifications:Push:Fcm:ProjectId")]
    [InlineData("Fcm", "zebda-dev", "needs Notifications:Push:Fcm:ProjectId")]
    [InlineData("Pigeon", null, "is not supported")]
    public async Task ApiHost_FailsToStart_WithAnInvalidPushProvider(string provider, string? projectId, string expected)
    {
        await using var app = factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("Notifications:Push:Provider", provider);
            if (projectId is not null)
            {
                b.UseSetting("Notifications:Push:Fcm:ProjectId", projectId);
            }
        });

        var exception = Should.Throw<Exception>(() => app.Server);

        exception.ToString().ShouldContain(expected);
    }

    [Fact]
    public async Task ApiHost_StartsWithFcm_WhenBothValuesAreSet()
    {
        await using var app = factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("Notifications:Push:Provider", "Fcm");
            b.UseSetting("Notifications:Push:Fcm:ProjectId", "zebda-dev");
            b.UseSetting("Notifications:Push:Fcm:ServiceAccountJson", "{\"type\":\"service_account\"}");
        });

        _ = app.Server;
        app.Services.GetRequiredService<IOptions<NotificationsOptions>>().Value.Push.Fcm.ProjectId.ShouldBe("zebda-dev");
    }

    [Fact]
    public async Task ProductionHost_WithTheConsolePushProvider_FailsToStart()
    {
        await using var production = new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Production");
            b.UseSetting("ConnectionStrings:Zebda", factory.ConnectionString);
            b.UseSetting("Jwt:SigningKeyPem", ZebdaApiFactory.SigningKeyPem);
            b.UseSetting("Identity:Otp:Pepper", ZebdaApiFactory.OtpPepper);
            b.UseSetting("Notifications:Push:Provider", "Console");
        });

        var exception = Should.Throw<Exception>(() => production.Server);

        exception.ToString().ShouldContain("Notifications:Push:Provider 'Console' must not be used in Production");
    }

    private sealed class FakeHostEnvironment(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;

        public string ApplicationName { get; set; } = "Zebda.Api";

        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;

        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
