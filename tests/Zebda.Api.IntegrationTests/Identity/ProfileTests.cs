using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Domain.Identity;

namespace Zebda.Api.IntegrationTests.Identity;

/// <summary>AC 10–11: profile-completion gate, status checks and <c>PUT /me</c>.</summary>
[Collection(ApiCollection.Name)]
public class ProfileTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task IncompleteProfile_AllowsProfileEndpoints_ButBlocksAddresses()
    {
        var session = await factory.SignInCustomerAsync();
        var client = factory.Client(session.AccessToken);

        var me = await client.GetAsync("/api/v1/me", Ct);
        me.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await me.JsonAsync();
        body.GetProperty("profileComplete").GetBoolean().ShouldBeFalse();
        body.GetProperty("phone").GetString().ShouldBe(IdentityTestHelpers.ToE164(session.Phone));

        (await client.PutAsJsonAsync("/api/v1/me/devices/current", new { deviceId = session.DeviceId, platform = "Android" }, Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var addresses = await client.GetAsync("/api/v1/me/addresses", Ct);
        var problem = await addresses.ShouldBeProblemAsync(HttpStatusCode.Forbidden, "profile.incomplete");
        problem.GetProperty("title").GetString().ShouldBe("أكمل بياناتك أولاً");

        (await client.PutAsJsonAsync("/api/v1/me", new { fullName = "منى حسن" }, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await client.GetAsync("/api/v1/me/addresses", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task IncompleteProfile_CanDeleteAccountAndLogout()
    {
        var session = await factory.SignInCustomerAsync();
        (await factory.Client(session.AccessToken).PostAsync("/api/v1/auth/logout", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var other = await factory.SignInCustomerAsync();
        (await factory.Client(other.AccessToken).DeleteAsync("/api/v1/me", Ct)).StatusCode.ShouldBe(HttpStatusCode.Accepted);
    }

    [Fact]
    public async Task BlockedCustomer_WithValidAccessToken_Gets403()
    {
        var session = await factory.SignInCompleteCustomerAsync();
        await factory.SetCustomerStatusAsync(session.CustomerId, CustomerStatus.Blocked);

        await (await factory.Client(session.AccessToken).GetAsync("/api/v1/me", Ct)).ShouldBeProblemAsync(HttpStatusCode.Forbidden, "customer.blocked");
    }

    [Fact]
    public async Task PendingDeletionCustomer_WithValidAccessToken_Gets401()
    {
        var session = await factory.SignInCompleteCustomerAsync();
        await factory.SetCustomerStatusAsync(session.CustomerId, CustomerStatus.PendingDeletion, DateTimeOffset.UtcNow);

        await (await factory.Client(session.AccessToken).GetAsync("/api/v1/me", Ct)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "common.unauthorized");
    }

    [Fact]
    public async Task PutMe_TrimsAndCollapsesName_LowerCasesEmail_AndEmptyEmailClearsIt()
    {
        var session = await factory.SignInCustomerAsync();
        var client = factory.Client(session.AccessToken);

        var response = await client.PutAsJsonAsync("/api/v1/me", new { fullName = "  أحمد    علي  ", email = "Ahmed.Ali@Example.COM" }, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await response.JsonAsync();
        body.GetProperty("fullName").GetString().ShouldBe("أحمد علي");
        body.GetProperty("email").GetString().ShouldBe("ahmed.ali@example.com");
        body.GetProperty("profileComplete").GetBoolean().ShouldBeTrue();

        var cleared = await (await client.PutAsJsonAsync("/api/v1/me", new { fullName = "أحمد علي", email = "" }, Ct)).JsonAsync();
        cleared.GetProperty("email").ValueKind.ShouldBe(System.Text.Json.JsonValueKind.Null);

        await using var db = factory.CreateDbContext();
        (await db.Customers.SingleAsync(c => c.Id == session.CustomerId, Ct)).Email.ShouldBeNull();
    }

    [Theory]
    [InlineData("أ", null, "fullName")]
    [InlineData(null, null, "fullName")]
    [InlineData("long", null, "fullName")]
    [InlineData("أحمد علي", "not-an-email", "email")]
    public async Task PutMe_InvalidInput_Returns400WithFieldError(string? fullName, string? email, string field)
    {
        var session = await factory.SignInCustomerAsync();
        if (fullName == "long")
        {
            fullName = new string('ب', 101);
        }

        var response = await factory.Client(session.AccessToken).PutAsJsonAsync("/api/v1/me", new { fullName, email }, Ct);

        var body = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");
        body.GetProperty("errors").TryGetProperty(field, out _).ShouldBeTrue(body.GetRawText());
    }
}
