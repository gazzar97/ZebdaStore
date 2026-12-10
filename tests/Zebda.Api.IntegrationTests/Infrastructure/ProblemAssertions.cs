using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Zebda.Api.IntegrationTests.Infrastructure;

internal static class ProblemAssertions
{
    public const string TypeBase = "https://zebda.example/errors/";

    public static async Task<JsonElement> ShouldBeProblemAsync(this HttpResponseMessage response, HttpStatusCode status, string code)
    {
        response.StatusCode.ShouldBe(status);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");

        var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        body.GetProperty("code").GetString().ShouldBe(code);
        body.GetProperty("status").GetInt32().ShouldBe((int)status);
        body.GetProperty("type").GetString().ShouldBe(TypeBase + code);
        body.GetProperty("traceId").GetString().ShouldNotBeNullOrWhiteSpace();
        body.GetProperty("title").GetString().ShouldNotBeNullOrWhiteSpace();
        return body;
    }

    public static bool IsArabic(string? text) => text is not null && text.Any(c => c is >= '؀' and <= 'ۿ');
}
