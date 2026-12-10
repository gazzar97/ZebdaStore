using Zebda.Api.IntegrationTests.Infrastructure;

namespace Zebda.Api.IntegrationTests;

[Collection(ApiCollection.Name)]
public class CorrelationIdTests(ZebdaApiFactory factory)
{
    private const string Header = "X-Correlation-Id";

    [Fact]
    public async Task ValidHeader_IsEchoed()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/ping");
        request.Headers.Add(Header, "abc-123");

        var response = await factory.CreateClient().SendAsync(request, TestContext.Current.CancellationToken);

        response.Headers.GetValues(Header).Single().ShouldBe("abc-123");
    }

    [Fact]
    public async Task MissingHeader_GetsGeneratedId()
    {
        var response = await factory.CreateClient().GetAsync("/api/v1/ping", TestContext.Current.CancellationToken);

        response.Headers.GetValues(Header).Single().ShouldNotBeNullOrWhiteSpace();
    }

    [Theory]
    [InlineData("has spaces!")]
    [InlineData("0123456789012345678901234567890123456789012345678901234567890123456789")]
    public async Task InvalidHeader_IsReplaced(string value)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/ping");
        request.Headers.TryAddWithoutValidation(Header, value);

        var response = await factory.CreateClient().SendAsync(request, TestContext.Current.CancellationToken);

        var returned = response.Headers.GetValues(Header).Single();
        returned.ShouldNotBe(value);
        returned.Length.ShouldBeInRange(1, 64);
    }

    [Fact]
    public async Task ErrorResponses_AlsoCarryTheHeader()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/test/throw");
        request.Headers.Add(Header, "err-1");

        var response = await factory.CreateClient().SendAsync(request, TestContext.Current.CancellationToken);

        response.Headers.GetValues(Header).Single().ShouldBe("err-1");
    }
}
