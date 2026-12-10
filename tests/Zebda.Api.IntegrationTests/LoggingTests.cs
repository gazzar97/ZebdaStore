using Serilog.Events;
using Zebda.Api.IntegrationTests.Infrastructure;

namespace Zebda.Api.IntegrationTests;

[Collection(ApiCollection.Name)]
public class LoggingTests(ZebdaApiFactory factory)
{
    [Fact]
    public async Task RequestLog_IncludesCorrelationId()
    {
        var correlationId = $"log-{Guid.NewGuid():N}";
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/ping");
        request.Headers.Add("X-Correlation-Id", correlationId);

        await factory.CreateClient().SendAsync(request, TestContext.Current.CancellationToken);

        LogEvent? requestLog = null;
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (requestLog is null && DateTime.UtcNow < deadline)
        {
            requestLog = factory.Logs.Events.FirstOrDefault(e =>
                e.MessageTemplate.Text.StartsWith("HTTP", StringComparison.Ordinal) &&
                e.Properties.TryGetValue("CorrelationId", out var value) &&
                value.ToString().Trim('"') == correlationId);
            if (requestLog is null)
            {
                await Task.Delay(50, TestContext.Current.CancellationToken);
            }
        }

        requestLog.ShouldNotBeNull();
        requestLog.Properties["RequestPath"].ToString().ShouldContain("/api/v1/ping");
        requestLog.Properties.ShouldNotContainKey("Authorization");
    }
}
