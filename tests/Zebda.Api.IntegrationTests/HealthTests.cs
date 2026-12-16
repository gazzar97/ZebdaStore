using System.Net;
using Microsoft.AspNetCore.Hosting;
using Zebda.Api.IntegrationTests.Infrastructure;

namespace Zebda.Api.IntegrationTests;

[Collection(ApiCollection.Name)]
public class HealthTests(ZebdaApiFactory factory)
{
    [Theory]
    [InlineData("/health/live")]
    [InlineData("/health/ready")]
    public async Task Health_WithReachableDatabase_Returns200(string path)
    {
        var response = await factory.CreateClient().GetAsync(path, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("true")]
    [InlineData("false")]
    public async Task Ready_WithUnreachableDatabase_Returns503_WhileLiveReturns200(string hangfireServerEnabled)
    {
        await using var unreachable = factory.WithWebHostBuilder(builder =>
        {
            ZebdaApiFactory.UseProduction(builder);
            builder.UseSetting("ConnectionStrings:Zebda", "Host=127.0.0.1;Port=1;Database=none;Username=none;Password=none;Timeout=3");
            builder.UseSetting("Database:MigrateOnStartup", "false");
            builder.UseSetting("Hangfire:ServerEnabled", hangfireServerEnabled);
        });

        // Host start (incl. the Hangfire server host) must not block on the database.
        var (ready, live) = await Task.Run(
            async () =>
            {
                var client = unreachable.CreateClient();
                var readyResponse = await client.GetAsync("/health/ready", TestContext.Current.CancellationToken);
                var liveResponse = await client.GetAsync("/health/live", TestContext.Current.CancellationToken);
                return (readyResponse, liveResponse);
            },
            TestContext.Current.CancellationToken).WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);

        ready.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        live.StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
