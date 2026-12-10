using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Zebda.Api.IntegrationTests.Infrastructure;

namespace Zebda.Api.IntegrationTests;

[Collection(ApiCollection.Name)]
public class OpenApiTests(ZebdaApiFactory factory)
{
    [Fact]
    public async Task OpenApiDocument_Is31_AndContainsPing()
    {
        var response = await factory.CreateClient().GetAsync("/openapi/v1.json", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var document = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        document.GetProperty("openapi").GetString()!.ShouldStartWith("3.1");
        document.GetProperty("paths").TryGetProperty("/api/v1/ping", out _).ShouldBeTrue();
    }

    [Fact]
    public async Task CommittedClientDocument_MatchesRuntimePingContract()
    {
        var committed = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(RepositoryRoot(), "src", "Zebda.ApiClient", "openapi", "v1.json"), TestContext.Current.CancellationToken));

        committed.RootElement.GetProperty("openapi").GetString()!.ShouldStartWith("3.1");
        committed.RootElement.GetProperty("paths").TryGetProperty("/api/v1/ping", out _).ShouldBeTrue();
    }

    [Fact]
    public async Task Scalar_IsAvailableInDevelopment()
    {
        var response = await factory.CreateClient().GetAsync("/scalar", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Scalar_Returns404InProduction()
    {
        await using var production = factory.WithWebHostBuilder(builder => builder.UseEnvironment("Production"));

        var response = await production.CreateClient().GetAsync("/scalar", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Zebda.sln")))
        {
            directory = directory.Parent;
        }

        return directory!.FullName;
    }
}
