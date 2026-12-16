using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Domain.Identity;

namespace Zebda.Api.IntegrationTests.Identity;

/// <summary>AUTH (D-055) AC 4: <c>POST /auth/login/options</c>.</summary>
[Collection(ApiCollection.Name)]
public class LoginOptionsTests(ZebdaApiFactory factory)
{
    private const string Password = "Pass-2026-word";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<bool> PasswordSetAsync(string phone)
    {
        var response = await factory.LoginOptionsAsync(phone);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        return (await response.JsonAsync()).GetProperty("passwordSet").GetBoolean();
    }

    [Fact]
    public async Task UnknownPhone_ReturnsFalse_AndCreatesNothing()
    {
        var phone = IdentityTestHelpers.RandomLocalPhone();

        (await PasswordSetAsync(phone)).ShouldBeFalse();

        await using var db = factory.CreateDbContext();
        (await db.Customers.CountAsync(c => c.PhoneE164 == IdentityTestHelpers.ToE164(phone), Ct)).ShouldBe(0);
        (await db.OtpChallenges.CountAsync(c => c.PhoneE164 == IdentityTestHelpers.ToE164(phone), Ct)).ShouldBe(0);
    }

    [Fact]
    public async Task CustomerWithoutPassword_ReturnsFalse_AndWritesNothing()
    {
        var session = await factory.SignInCustomerAsync();
        await using var before = factory.CreateDbContext();
        var updatedAt = (await before.Customers.AsNoTracking().SingleAsync(c => c.Id == session.CustomerId, Ct)).UpdatedAt;

        (await PasswordSetAsync(session.Phone)).ShouldBeFalse();

        await using var after = factory.CreateDbContext();
        (await after.Customers.AsNoTracking().SingleAsync(c => c.Id == session.CustomerId, Ct)).UpdatedAt.ShouldBe(updatedAt);
    }

    [Theory]
    [InlineData(CustomerStatus.Active)]
    [InlineData(CustomerStatus.Blocked)]
    [InlineData(CustomerStatus.PendingDeletion)]
    public async Task CustomerWithPassword_ReturnsTrue_InAnyLiveStatus(CustomerStatus status)
    {
        var session = await factory.SignInCustomerWithPasswordAsync(Password);
        await factory.SetCustomerStatusAsync(session.CustomerId, status, status == CustomerStatus.PendingDeletion ? factory.Clock.GetUtcNow() : null);

        (await PasswordSetAsync(session.Phone)).ShouldBeTrue();
        (await PasswordSetAsync("+2" + session.Phone)).ShouldBeTrue();
        var arabic = string.Concat(session.Phone.Select(c => (char)('٠' + (c - '0'))));
        (await PasswordSetAsync(arabic)).ShouldBeTrue();
    }

    [Theory]
    [InlineData("01301234567")]
    [InlineData("123")]
    [InlineData("")]
    public async Task InvalidPhone_Returns400_WithPhoneError(string phone)
    {
        var response = await factory.LoginOptionsAsync(phone);

        var body = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");
        body.GetProperty("errors").GetProperty("phone")[0].GetString().ShouldBe(PhoneNumber.InvalidMessage);
    }

    [Fact]
    public async Task ThirtyFirstRequestFromOneIp_Returns429CommonRateLimited()
    {
        await using var limited = factory.WithWebHostBuilder(builder => builder.UseSetting("RateLimiting:Policies:login-options:PermitLimit", "30"));
        var client = limited.CreateClient();
        client.DefaultRequestHeaders.Add(TestClientIpStartupFilter.HeaderName, "198.51.100.31");

        for (var i = 0; i < 30; i++)
        {
            var ok = await client.PostAsJsonAsync("/api/v1/auth/login/options", new { phone = IdentityTestHelpers.RandomLocalPhone() }, Ct);
            ok.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        var rejected = await client.PostAsJsonAsync("/api/v1/auth/login/options", new { phone = IdentityTestHelpers.RandomLocalPhone() }, Ct);

        await rejected.ShouldBeProblemAsync(HttpStatusCode.TooManyRequests, "common.rate_limited");
        rejected.Headers.RetryAfter.ShouldNotBeNull();
    }
}
