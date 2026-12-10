using System.Net;
using System.Net.Http.Json;
using System.Text;
using Zebda.Api.Http;
using Zebda.Api.IntegrationTests.Infrastructure;

namespace Zebda.Api.IntegrationTests;

[Collection(ApiCollection.Name)]
public class ProblemDetailsTests(ZebdaApiFactory factory)
{
    [Fact]
    public async Task UnknownRoute_Returns404ProblemDetails()
    {
        var response = await factory.CreateClient().GetAsync("/api/v1/does-not-exist", TestContext.Current.CancellationToken);

        var body = await response.ShouldBeProblemAsync(HttpStatusCode.NotFound, "common.not_found");
        body.GetProperty("title").GetString().ShouldBe(CommonErrors.NotFound.Title);
        ProblemAssertions.IsArabic(body.GetProperty("title").GetString()).ShouldBeTrue();
    }

    [Fact]
    public async Task WrongMethod_Returns405_WithRequestRejectedFallback()
    {
        using var content = new StringContent("{}", Encoding.UTF8, "application/json");

        var response = await factory.CreateClient().PutAsync("/api/v1/ping", content, TestContext.Current.CancellationToken);

        var body = await response.ShouldBeProblemAsync(HttpStatusCode.MethodNotAllowed, "common.request_rejected");
        body.GetProperty("title").GetString().ShouldBe("تعذّر تنفيذ الطلب بهذه الصيغة");
    }

    [Fact]
    public async Task UnsupportedMediaType_Returns415_WithRequestRejectedFallback()
    {
        using var content = new StringContent("name=x", Encoding.UTF8, "text/plain");

        var response = await factory.CreateClient().PostAsync("/api/v1/test/validated", content, TestContext.Current.CancellationToken);

        var body = await response.ShouldBeProblemAsync(HttpStatusCode.UnsupportedMediaType, "common.request_rejected");
        ProblemAssertions.IsArabic(body.GetProperty("title").GetString()).ShouldBeTrue();
    }

    [Fact]
    public async Task MalformedJson_HasNoFieldErrors()
    {
        using var content = new StringContent("{not json", Encoding.UTF8, "application/json");

        var response = await factory.CreateClient().PostAsync("/api/v1/test/validated", content, TestContext.Current.CancellationToken);

        var body = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");
        body.TryGetProperty("errors", out _).ShouldBeFalse();
    }

    [Fact]
    public async Task InvalidBody_Returns400_WithCamelCaseFieldErrors()
    {
        var response = await factory.CreateClient().PostAsJsonAsync(
            "/api/v1/test/validated", new { name = "", quantity = 0 }, TestContext.Current.CancellationToken);

        var body = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");
        var errors = body.GetProperty("errors");
        errors.EnumerateObject().Select(p => p.Name).ShouldBe(["name", "quantity"], ignoreOrder: true);
        ProblemAssertions.IsArabic(errors.GetProperty("name")[0].GetString()).ShouldBeTrue();
    }

    [Fact]
    public async Task ValidBody_PassesValidation()
    {
        var response = await factory.CreateClient().PostAsJsonAsync(
            "/api/v1/test/validated", new { name = "زبدة", quantity = 2 }, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task MalformedJson_Returns400Validation()
    {
        using var content = new StringContent("{not json", Encoding.UTF8, "application/json");

        var response = await factory.CreateClient().PostAsync("/api/v1/test/validated", content, TestContext.Current.CancellationToken);

        await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");
    }

    [Fact]
    public async Task ConflictResult_Returns409_WithItsCode()
    {
        var response = await factory.CreateClient().GetAsync("/api/v1/test/conflict", TestContext.Current.CancellationToken);

        var body = await response.ShouldBeProblemAsync(HttpStatusCode.Conflict, "test.conflict");
        body.GetProperty("title").GetString().ShouldBe("تعارض تجريبي");
        body.GetProperty("detail").GetString().ShouldBe("detail for client");
    }

    [Fact]
    public async Task SuccessResult_Returns200()
    {
        var response = await factory.CreateClient().GetAsync("/api/v1/test/result-ok", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task UnhandledException_Returns500_WithoutExceptionDetails()
    {
        var response = await factory.CreateClient().GetAsync("/api/v1/test/throw", TestContext.Current.CancellationToken);

        var body = await response.ShouldBeProblemAsync(HttpStatusCode.InternalServerError, "common.internal_error");
        var raw = body.GetRawText();
        raw.ShouldNotContain(TestEndpoints.SecretMessage);
        raw.ShouldNotContain("InvalidOperationException");
        raw.ShouldNotContain("   at ");
        body.TryGetProperty("detail", out _).ShouldBeFalse();
    }
}
