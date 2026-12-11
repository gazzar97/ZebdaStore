using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Zebda.Api.IntegrationTests.Infrastructure;

namespace Zebda.Api.IntegrationTests.Identity;

/// <summary>AC 12: address book rules (default handling, limit, ownership, ordering).</summary>
[Collection(ApiCollection.Name)]
public class AddressTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static object Address(string label, bool isDefault = false, decimal? latitude = null, decimal? longitude = null) => new
    {
        label,
        governorate = "القاهرة",
        cityArea = "مدينة نصر",
        street = "شارع عباس العقاد",
        building = "12",
        floor = (string?)null,
        apartment = (string?)null,
        landmark = (string?)null,
        latitude,
        longitude,
        isDefault,
    };

    private static async Task<JsonElement> CreateAsync(HttpClient client, object address)
    {
        var response = await client.PostAsJsonAsync("/api/v1/me/addresses", address, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync(Ct));
        return await response.JsonAsync();
    }

    private static async Task<List<(Guid Id, string Label, bool IsDefault)>> ListAsync(HttpClient client)
    {
        var body = await (await client.GetAsync("/api/v1/me/addresses", Ct)).JsonAsync();
        return body.EnumerateArray()
            .Select(a => (a.GetProperty("id").GetGuid(), a.GetProperty("label").GetString()!, a.GetProperty("isDefault").GetBoolean()))
            .ToList();
    }

    [Fact]
    public async Task FirstAddress_IsDefault_WithLocation()
    {
        var session = await factory.SignInCompleteCustomerAsync();
        var client = factory.Client(session.AccessToken);

        var response = await client.PostAsJsonAsync("/api/v1/me/addresses", Address("البيت", latitude: 30.0444m, longitude: 31.2357m), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var body = await response.JsonAsync();
        body.GetProperty("isDefault").GetBoolean().ShouldBeTrue();
        body.GetProperty("latitude").GetDecimal().ShouldBe(30.0444m);
        response.Headers.Location!.ToString().ShouldBe($"/api/v1/me/addresses/{body.GetProperty("id").GetGuid()}");
    }

    [Fact]
    public async Task DefaultMoves_IsIgnoredWhenUnset_AndDeletingDefaultPromotesNewest()
    {
        var session = await factory.SignInCompleteCustomerAsync();
        var client = factory.Client(session.AccessToken);
        var home = await CreateAsync(client, Address("البيت"));
        var work = await CreateAsync(client, Address("الشغل", isDefault: true));
        var family = await CreateAsync(client, Address("بيت العيلة"));

        var list = await ListAsync(client);
        list.Select(a => a.Label).ShouldBe(["الشغل", "بيت العيلة", "البيت"]);
        list.Single(a => a.IsDefault).Label.ShouldBe("الشغل");

        // isDefault false on the default address is ignored.
        var update = await client.PutAsJsonAsync($"/api/v1/me/addresses/{work.GetProperty("id").GetGuid()}", Address("المكتب", isDefault: false), Ct);
        update.StatusCode.ShouldBe(HttpStatusCode.OK);
        var updated = await update.JsonAsync();
        updated.GetProperty("isDefault").GetBoolean().ShouldBeTrue();
        updated.GetProperty("label").GetString().ShouldBe("المكتب");

        // Setting another default moves it.
        (await client.PutAsJsonAsync($"/api/v1/me/addresses/{home.GetProperty("id").GetGuid()}", Address("البيت", isDefault: true), Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ListAsync(client)).Single(a => a.IsDefault).Label.ShouldBe("البيت");

        // Deleting the default promotes the most recently created remaining one.
        (await client.DeleteAsync($"/api/v1/me/addresses/{home.GetProperty("id").GetGuid()}", Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var remaining = await ListAsync(client);
        remaining.Count.ShouldBe(2);
        remaining[0].Id.ShouldBe(family.GetProperty("id").GetGuid());
        remaining[0].IsDefault.ShouldBeTrue();
        remaining.Count(a => a.IsDefault).ShouldBe(1);
    }

    [Theory]
    [InlineData(30.1, null, "longitude")]
    [InlineData(null, 31.2, "latitude")]
    [InlineData(91.0, 31.2, "latitude")]
    public async Task InvalidCoordinates_Return400(double? latitude, double? longitude, string field)
    {
        var session = await factory.SignInCompleteCustomerAsync();

        var response = await factory.Client(session.AccessToken).PostAsJsonAsync(
            "/api/v1/me/addresses", Address("البيت", latitude: (decimal?)latitude, longitude: (decimal?)longitude), Ct);

        var body = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");
        body.GetProperty("errors").EnumerateObject().Select(p => p.Name).ShouldContain(field, body.GetRawText());
    }

    [Fact]
    public async Task MissingRequiredFields_Return400()
    {
        var session = await factory.SignInCompleteCustomerAsync();

        var response = await factory.Client(session.AccessToken).PostAsJsonAsync("/api/v1/me/addresses", new { label = "", governorate = "", cityArea = "", street = "" }, Ct);

        var errors = (await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed")).GetProperty("errors");
        errors.EnumerateObject().Select(p => p.Name).ShouldBe(["label", "governorate", "cityArea", "street"], ignoreOrder: true);
    }

    [Fact]
    public async Task TwentyFirstAddress_Returns409()
    {
        var session = await factory.SignInCompleteCustomerAsync();
        var client = factory.Client(session.AccessToken);
        for (var i = 0; i < 20; i++)
        {
            await CreateAsync(client, Address($"عنوان {i}"));
        }

        var response = await client.PostAsJsonAsync("/api/v1/me/addresses", Address("الأخير"), Ct);

        var body = await response.ShouldBeProblemAsync(HttpStatusCode.Conflict, "address.limit_reached");
        body.GetProperty("title").GetString().ShouldBe("وصلت للحد الأقصى لعدد العناوين");
    }

    [Fact]
    public async Task OtherCustomersOrUnknownAddress_Returns404()
    {
        var owner = await factory.SignInCompleteCustomerAsync();
        var address = await CreateAsync(factory.Client(owner.AccessToken), Address("البيت"));
        var intruder = factory.Client((await factory.SignInCompleteCustomerAsync()).AccessToken);
        var id = address.GetProperty("id").GetGuid();

        await (await intruder.PutAsJsonAsync($"/api/v1/me/addresses/{id}", Address("سرقة"), Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "common.not_found");
        await (await intruder.DeleteAsync($"/api/v1/me/addresses/{id}", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "common.not_found");
        await (await intruder.DeleteAsync($"/api/v1/me/addresses/{Guid.CreateVersion7()}", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "common.not_found");
        (await ListAsync(factory.Client(owner.AccessToken))).ShouldHaveSingleItem().Label.ShouldBe("البيت");
    }
}
