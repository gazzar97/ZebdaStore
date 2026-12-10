using System.Net;
using Hangfire;
using Hangfire.Storage;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Infrastructure.Platform;

namespace Zebda.Api.IntegrationTests;

[Collection(ApiCollection.Name)]
public class HangfireTests(ZebdaApiFactory factory)
{
    [Fact]
    public async Task Storage_IsInitialisedInHangfireSchema()
    {
        var tables = await factory.QueryAsync(
            "SELECT table_name FROM information_schema.tables WHERE table_schema = 'hangfire'",
            r => r.GetString(0));

        tables.ShouldContain("job");
        tables.ShouldContain("set");
    }

    [Fact]
    public async Task PurgeIdempotencyKeysJob_IsRegisteredAsRecurringJob()
    {
        var storage = factory.Services.GetRequiredService<JobStorage>();

        var deadline = DateTime.UtcNow.AddSeconds(20);
        List<RecurringJobDto> jobs;
        do
        {
            using var connection = storage.GetConnection();
            jobs = connection.GetRecurringJobs();
            if (jobs.Any(j => j.Id == PurgeIdempotencyKeysJob.JobId))
            {
                break;
            }

            await Task.Delay(200, TestContext.Current.CancellationToken);
        }
        while (DateTime.UtcNow < deadline);

        var job = jobs.Where(j => j.Id == PurgeIdempotencyKeysJob.JobId).ShouldHaveSingleItem();
        job.Cron.ShouldBe(Cron.Daily());
    }

    [Fact]
    public async Task Server_StartsInBackground_WhenEnabledAndDatabaseReachable()
    {
        await using var withServer = factory.WithWebHostBuilder(builder => builder.UseSetting("Hangfire:ServerEnabled", "true"));
        _ = withServer.Server;
        var storage = withServer.Services.GetRequiredService<JobStorage>();

        var deadline = DateTime.UtcNow.AddSeconds(30);
        var servers = 0L;
        while (servers == 0 && DateTime.UtcNow < deadline)
        {
            servers = storage.GetMonitoringApi().Servers().Count;
            if (servers == 0)
            {
                await Task.Delay(200, TestContext.Current.CancellationToken);
            }
        }

        servers.ShouldBeGreaterThan(0);
    }

    [Fact]
    public async Task Dashboard_IsMappedInDevelopment()
    {
        var response = await factory.CreateClient().GetAsync("/hangfire", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Dashboard_IsNotMappedOutsideDevelopment()
    {
        await using var production = factory.WithWebHostBuilder(builder => builder.UseEnvironment("Production"));

        var response = await production.CreateClient().GetAsync("/hangfire", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
