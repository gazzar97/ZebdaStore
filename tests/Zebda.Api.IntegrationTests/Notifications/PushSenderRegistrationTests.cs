using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Application.Notifications.Abstractions;
using Zebda.Infrastructure;
using Zebda.Infrastructure.Notifications;

namespace Zebda.Api.IntegrationTests.Notifications;

/// <summary>B2: <c>Notifications:Push:Provider</c> picks the sender; every test host uses the fake (no test reaches Google).</summary>
[Collection(ApiCollection.Name)]
public class PushSenderRegistrationTests(ZebdaApiFactory factory)
{
    private static ServiceProvider Services(string? provider, int timeoutSeconds = 10)
    {
        var settings = new Dictionary<string, string?>
        {
            ["ConnectionStrings:Zebda"] = "Host=unused",
            ["Notifications:Push:Fcm:ProjectId"] = "zebda-dev",
            ["Notifications:Push:Fcm:ServiceAccountJson"] = "{}",
            ["Notifications:Push:Fcm:TimeoutSeconds"] = timeoutSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture),
        };
        if (provider is not null)
        {
            settings["Notifications:Push:Provider"] = provider;
        }

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddLogging();
        services.AddInfrastructure(configuration, runtimeServices: false);
        return services.BuildServiceProvider();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Console")]
    [InlineData("console")]
    public void ConsoleProvider_ResolvesTheConsoleSender(string? provider)
    {
        using var services = Services(provider);

        services.GetRequiredService<IPushSender>().ShouldBeOfType<ConsolePushSender>();
    }

    [Theory]
    [InlineData("Fcm")]
    [InlineData("FCM")]
    public void FcmProvider_ResolvesTheFcmSender_WithoutBuildingTheCredential(string provider)
    {
        using var services = Services(provider);

        services.GetRequiredService<IPushSender>().ShouldBeOfType<FcmPushSender>();
        services.GetRequiredService<IFcmAccessTokenSource>().ShouldBeOfType<GoogleFcmAccessTokenSource>().IsCredentialCreated.ShouldBeFalse();
        services.GetRequiredService<IFcmAccessTokenSource>().ShouldBeSameAs(services.GetRequiredService<IFcmAccessTokenSource>());
    }

    [Fact]
    public void FcmHttpClient_UsesTheFcmHostAndTheConfiguredTimeout()
    {
        using var services = Services("Fcm", timeoutSeconds: 7);

        var client = services.GetRequiredService<IHttpClientFactory>().CreateClient(nameof(FcmPushSender));

        client.BaseAddress.ShouldBe(new Uri("https://fcm.googleapis.com/"));
        client.Timeout.ShouldBe(TimeSpan.FromSeconds(7));
    }

    [Fact]
    public void TheTestFactory_UsesTheFakeSender()
    {
        using var scope = factory.Services.CreateScope();

        scope.ServiceProvider.GetRequiredService<IPushSender>().ShouldBeSameAs(factory.Push);
    }

    [Fact]
    public async Task ProductionAndFcmHostsOfTheFactory_UseTheFakeSenderToo()
    {
        await using var production = factory.WithWebHostBuilder(ZebdaApiFactory.UseProduction);

        _ = production.Server;
        production.Services.GetRequiredService<IPushSender>().ShouldBeSameAs(factory.Push);
        production.Services.GetRequiredService<IFcmAccessTokenSource>().ShouldBeOfType<GoogleFcmAccessTokenSource>().IsCredentialCreated.ShouldBeFalse();
    }
}
