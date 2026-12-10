using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Zebda.ApiClient;

namespace Zebda.Admin.Tests;

internal static class FakeApi
{
    public static IZebdaApiClient Up()
    {
        var api = Substitute.For<IZebdaApiClient>();
        api.PingAsync().Returns(new PingResponse { Status = "ok", ServerTime = DateTimeOffset.UtcNow });
        api.PingAsync(Arg.Any<CancellationToken>()).Returns(new PingResponse { Status = "ok", ServerTime = DateTimeOffset.UtcNow });
        return api;
    }

    public static IZebdaApiClient Down()
    {
        var api = Substitute.For<IZebdaApiClient>();
        api.PingAsync().ThrowsAsync(new HttpRequestException("connection refused"));
        api.PingAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new HttpRequestException("connection refused"));
        return api;
    }
}
