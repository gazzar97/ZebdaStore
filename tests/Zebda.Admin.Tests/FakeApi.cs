using System.Text.Json;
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

    /// <summary>
    /// The exception the generated client throws for this answer: for the statuses of the OpenAPI file the parsed body in <c>Result</c>
    /// and an empty <c>Response</c>, for all others only the text.
    /// </summary>
    public static ZebdaApiException Problem(int status, string code, string title, string? errorsJson = null)
    {
        const string Message = "API error";
        const string TraceId = "00-1";
        var type = $"https://zebda.example/errors/{code}";
        var headers = new Dictionary<string, IEnumerable<string>>();
        switch (status)
        {
            case 400:
                var errors = errorsJson is null ? [] : JsonSerializer.Deserialize<Dictionary<string, ICollection<string>>>(errorsJson)!;
                var invalid = new HttpValidationProblemDetails { Type = type, Title = title, Status = status, Code = code, TraceId = TraceId, Errors = errors };
                return new ZebdaApiException<HttpValidationProblemDetails>(Message, status, string.Empty, headers, invalid, null);
            case 401 or 403 or 404 or 409 or 412 or 413 or 422 or 428 or 429:
                var problem = new ProblemDetails { Type = type, Title = title, Status = status, Code = code, TraceId = TraceId };
                return new ZebdaApiException<ProblemDetails>(Message, status, string.Empty, headers, problem, null);
            default:
                var text = JsonSerializer.Serialize(new { type, title, status, code, traceId = TraceId });
                return new ZebdaApiException(Message, status, text, headers, null);
        }
    }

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
