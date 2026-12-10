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

    public static ZebdaApiException Problem(int status, string code, string title, string? errorsJson = null) =>
        new(
            "API error",
            status,
            $$"""{"type":"https://zebda.example/errors/{{code}}","title":"{{title}}","status":{{status}},"code":"{{code}}","traceId":"00-1"{{(errorsJson is null ? string.Empty : ",\"errors\":" + errorsJson)}}}""",
            new Dictionary<string, IEnumerable<string>>(),
            null);

    public static AdminAuthResponse Auth(bool mustChangePassword = false, params string[] permissions) => new()
    {
        AccessToken = "access-token",
        AccessTokenExpiresAt = DateTimeOffset.UtcNow.AddMinutes(15),
        RefreshToken = "refresh-token",
        RefreshTokenExpiresAt = DateTimeOffset.UtcNow.AddMinutes(30),
        Admin = new AdminProfile
        {
            Id = Guid.NewGuid(),
            Email = "owner@zebda.test",
            FullName = "مدير التجربة",
            MustChangePassword = mustChangePassword,
            Roles = ["SuperAdmin"],
            Permissions = permissions,
        },
    };

    public static SwaggerResponse<T> Versioned<T>(T value, string etag, int status = 200) =>
        new(status, new Dictionary<string, IEnumerable<string>> { ["ETag"] = [etag] }, value);
}
