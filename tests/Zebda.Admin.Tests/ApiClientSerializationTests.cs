using System.Net;
using System.Text;
using Zebda.ApiClient;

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

    private static ZebdaApiClient Client(string json) =>
        new(new HttpClient(new JsonHandler(json)) { BaseAddress = new Uri("http://api.test/") });

    private sealed class JsonHandler(string json) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") });
    }
}
