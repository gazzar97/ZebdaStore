using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Zebda.ApiClient;
using Zebda.Tests.Shared;

namespace Zebda.Admin.Tests;

/// <summary>The generated client must read lists of enums, which the API sends as names.</summary>
public sealed class ApiClientSerializationTests
{
    [Fact]
    public async Task AdminGetOrder_reads_next_statuses_sent_as_names()
    {
        var api = Client("""{ "status": "Pending", "history": [{ "fromStatus": null, "toStatus": "Pending", "actorType": "Customer" }], "nextStatuses": ["Confirmed", "OutForDelivery"] }""");

        var order = await api.AdminGetOrderAsync(Guid.NewGuid(), TestContext.Current.CancellationToken);

        order.NextStatuses.ShouldBe([OrderStatus.Confirmed, OrderStatus.OutForDelivery]);
        order.History.Single().FromStatus.ShouldBeNull();
    }

    [Fact]
    public async Task AdminGetCustomer_reads_device_platforms_sent_as_names()
    {
        var name = Enum.GetNames<DevicePlatform>()[0];
        var api = Client($$"""{ "devices": { "platforms": ["{{name}}"] } }""");

        var customer = await api.AdminGetCustomerAsync(Guid.NewGuid(), TestContext.Current.CancellationToken);

        customer.Devices.Platforms.ShouldBe([Enum.Parse<DevicePlatform>(name)]);
    }

    /// <summary>P5 A4b: the pages need the title, the code and the field errors of a real answer, not only of a fake exception.</summary>
    [Theory]
    [InlineData(400, "common.validation_failed", ",\"errors\":{\"amount\":[\"خطأ ١\",\"خطأ ٢\"]}")]
    [InlineData(404, "common.not_found", "")]
    [InlineData(409, "rewards.insufficient_balance", "")]
    [InlineData(412, "common.precondition_failed", "")]
    [InlineData(500, "common.unexpected", "")]
    public async Task TryGetProblem_ReadsTheBodyOfADocumentedAndAnUndocumentedStatus(int status, string code, string errors)
    {
        var api = Client($$"""{"type":"x","title":"عنوان","status":{{status}},"code":"{{code}}","traceId":"1"{{errors}}}""", (HttpStatusCode)status);

        var exception = await Should.ThrowAsync<ZebdaApiException>(() =>
            api.AdminAdjustCustomerRewardsAsync(Guid.NewGuid(), Guid.NewGuid(), new AdjustRewardsRequest { Amount = 1, Reason = "سبب" }, TestContext.Current.CancellationToken));

        exception.TryGetProblem(out var problem).ShouldBeTrue();
        (problem.Code, problem.Title, problem.Status).ShouldBe((code, "عنوان", status));
        problem.Errors.SelectMany(e => e.Value.Prepend(e.Key)).ShouldBe(errors.Length == 0 ? [] : ["amount", "خطأ ١", "خطأ ٢"]);
    }

    /// <summary>A new problem type in the OpenAPI file needs a case in <c>TryGetProblem</c>; without it the pages show the general error.</summary>
    [Fact]
    public void TryGetProblem_ReadsEveryProblemTypeOfTheGeneratedClient()
    {
        var source = File.ReadAllText(RepositoryRoot.File("src", "Zebda.ApiClient", "Generated", "ZebdaApiClient.cs"));
        var names = Regex.Matches(source, @"new ZebdaApiException<([^>]+)>\(").Select(m => m.Groups[1].Value).Distinct().ToList();
        names.ShouldContain(nameof(ProblemDetails));

        names.Where(name => !IsRead(name)).ShouldBeEmpty();
    }

    private static bool IsRead(string typeName)
    {
        if (typeof(ZebdaApiException).Assembly.GetType($"Zebda.ApiClient.{typeName}") is not { } type)
        {
            return false;
        }

        var body = Activator.CreateInstance(type)!;
        type.GetProperty("Code")?.SetValue(body, "test.code");
        type.GetProperty("Title")?.SetValue(body, "عنوان");
        var exception = (ZebdaApiException)Activator.CreateInstance(
            typeof(ZebdaApiException<>).MakeGenericType(type), "API error", 409, string.Empty, new Dictionary<string, IEnumerable<string>>(), body, null)!;
        return exception.TryGetProblem(out var problem) && (problem.Code, problem.Title) == ("test.code", "عنوان");
    }

    private static ZebdaApiClient Client(string json, HttpStatusCode status = HttpStatusCode.OK) =>
        new(new HttpClient(new JsonHandler(json, status)) { BaseAddress = new Uri("http://api.test/") });

    private sealed class JsonHandler(string json, HttpStatusCode status) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") });
    }
}
