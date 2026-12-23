using System.Net;
using System.Net.Http.Json;
using Zebda.Api.IntegrationTests.Infrastructure;

namespace Zebda.Api.IntegrationTests.Pricing;

/// <summary>P3 AC 13: settings defaults, per-section If-Match, validation, audit and the OTP effect.</summary>
[Collection(ApiCollection.Name)]
public sealed class AdminSettingsTests(ZebdaApiFactory factory) : IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync() => new(factory.ResetSettingsAsync());

    public ValueTask DisposeAsync() => new(factory.ResetSettingsAsync());

    [Fact]
    public async Task EmptyTable_ReturnsTheDefaults_WithVersionZero()
    {
        var admin = await factory.SuperAdminClientAsync();

        var settings = await (await admin.GetAsync("/api/v1/admin/settings", Ct)).JsonAsync();

        var delivery = settings.GetProperty("delivery");
        (delivery.Long("flatFee"), delivery.Long("freeThreshold"), delivery.Long("minOrder")).ShouldBe((2500L, 50000L, 15000L));
        delivery.GetProperty("version").GetString().ShouldBe("0");
        delivery.GetProperty("updatedAt").ValueKind.ShouldBe(System.Text.Json.JsonValueKind.Null);
        settings.GetProperty("discountCap").GetProperty("maxPercentBp").GetInt32().ShouldBe(3000);
        var otp = settings.GetProperty("otp");
        (otp.GetProperty("ttlSeconds").GetInt32(), otp.GetProperty("maxAttempts").GetInt32(), otp.GetProperty("resendSeconds").GetInt32(), otp.GetProperty("maxPerHour").GetInt32())
            .ShouldBe((300, 5, 60, 5));
        otp.GetProperty("version").GetString().ShouldBe("0");
        var rewards = settings.GetProperty("rewards");
        (rewards.Long("defaultExpiryDays"), rewards.GetProperty("version").GetString()).ShouldBe((90, "0"));
        rewards.GetProperty("updatedAt").ValueKind.ShouldBe(System.Text.Json.JsonValueKind.Null);
    }

    /// <summary>P5 A4a AC 8.</summary>
    [Fact]
    public async Task Rewards_NeedsIfMatch_RejectsAStaleOne_AndIsAudited()
    {
        const string Url = "/api/v1/admin/settings/rewards";
        var session = await factory.SignInSuperAdminAsync();
        var admin = factory.Client(session.AccessToken);
        await (await admin.SendJsonAsync(HttpMethod.Put, Url, new { defaultExpiryDays = 30 })).ShouldBeProblemAsync(HttpStatusCode.PreconditionRequired, "common.precondition_required");

        var first = await admin.SendJsonAsync(HttpMethod.Put, Url, new { defaultExpiryDays = 3650 }, "\"0\"");
        first.StatusCode.ShouldBe(HttpStatusCode.OK);
        await (await admin.SendJsonAsync(HttpMethod.Put, Url, new { defaultExpiryDays = 5 }, "\"0\"")).ShouldBeProblemAsync(HttpStatusCode.PreconditionFailed, "common.precondition_failed");
        (await admin.SendJsonAsync(HttpMethod.Put, Url, new { defaultExpiryDays = 1 }, first.ETag())).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await (await admin.GetAsync("/api/v1/admin/settings", Ct)).JsonAsync()).GetProperty("rewards").Long("defaultExpiryDays").ShouldBe(1);

        // Only this admin's rows: other tests change the same setting with the clock in the future.
        (await factory.QueryAsync($"SELECT action FROM platform.audit_logs WHERE entity_type = 'app_setting' AND entity_id = 'rewards' AND admin_user_id = '{session.Account.Id}' ORDER BY created_at DESC", r => r.GetString(0)))
            .ShouldBe(["app_setting.update", "app_setting.create"]);
    }

    [Fact]
    public async Task Save_UsesIfMatchPerSection_AndIsAudited()
    {
        var admin = await factory.SuperAdminClientAsync();
        var body = new { flatFee = 3000, freeThreshold = 60000, minOrder = 20000 };

        await (await admin.SendJsonAsync(HttpMethod.Put, "/api/v1/admin/settings/delivery", body)).ShouldBeProblemAsync(HttpStatusCode.PreconditionRequired, "common.precondition_required");

        var first = await admin.SendJsonAsync(HttpMethod.Put, "/api/v1/admin/settings/delivery", body, "\"0\"");
        first.StatusCode.ShouldBe(HttpStatusCode.OK);
        var saved = await first.JsonAsync();
        saved.Long("flatFee").ShouldBe(3000);
        first.ETag().ShouldBe($"\"{saved.GetProperty("version").GetString()}\"");
        saved.GetProperty("updatedAt").ValueKind.ShouldBe(System.Text.Json.JsonValueKind.String);

        await (await admin.SendJsonAsync(HttpMethod.Put, "/api/v1/admin/settings/delivery", body, "\"0\"")).ShouldBeProblemAsync(HttpStatusCode.PreconditionFailed, "common.precondition_failed");

        var second = await admin.SendJsonAsync(HttpMethod.Put, "/api/v1/admin/settings/delivery", new { flatFee = 0, freeThreshold = 0, minOrder = 0 }, first.ETag());
        second.StatusCode.ShouldBe(HttpStatusCode.OK);
        await (await admin.SendJsonAsync(HttpMethod.Put, "/api/v1/admin/settings/delivery", body, first.ETag())).ShouldBeProblemAsync(HttpStatusCode.PreconditionFailed, "common.precondition_failed");

        var settings = await (await admin.GetAsync("/api/v1/admin/settings", Ct)).JsonAsync();
        settings.GetProperty("delivery").Long("flatFee").ShouldBe(0);
        settings.GetProperty("discountCap").GetProperty("version").GetString().ShouldBe("0");

        var audit = await factory.QueryAsync("SELECT action FROM platform.audit_logs WHERE entity_type = 'app_setting' AND entity_id = 'delivery' ORDER BY created_at DESC LIMIT 2", r => r.GetString(0));
        audit.ShouldBe(["app_setting.update", "app_setting.create"]);
    }

    public static TheoryData<string, string, string> InvalidBodies => new()
    {
        { "delivery", """{"flatFee":-1,"freeThreshold":50000,"minOrder":15000}""", "flatFee" },
        { "delivery", """{"flatFee":100001,"freeThreshold":50000,"minOrder":15000}""", "flatFee" },
        { "delivery", """{"flatFee":2500,"freeThreshold":14999,"minOrder":15000}""", "freeThreshold" },
        { "delivery", """{"flatFee":2500,"freeThreshold":10000001,"minOrder":15000}""", "freeThreshold" },
        { "delivery", """{"flatFee":2500,"freeThreshold":50000,"minOrder":-1}""", "minOrder" },
        { "discount-cap", """{"maxPercentBp":10001}""", "maxPercentBp" },
        { "discount-cap", """{"maxPercentBp":-1}""", "maxPercentBp" },
        { "rewards", """{"defaultExpiryDays":0}""", "defaultExpiryDays" },
        { "rewards", """{"defaultExpiryDays":3651}""", "defaultExpiryDays" },
        { "otp", """{"ttlSeconds":59,"maxAttempts":5,"resendSeconds":60,"maxPerHour":5}""", "ttlSeconds" },
        { "otp", """{"ttlSeconds":901,"maxAttempts":5,"resendSeconds":60,"maxPerHour":5}""", "ttlSeconds" },
        { "otp", """{"ttlSeconds":300,"maxAttempts":2,"resendSeconds":60,"maxPerHour":5}""", "maxAttempts" },
        { "otp", """{"ttlSeconds":300,"maxAttempts":11,"resendSeconds":60,"maxPerHour":5}""", "maxAttempts" },
        { "otp", """{"ttlSeconds":300,"maxAttempts":5,"resendSeconds":29,"maxPerHour":5}""", "resendSeconds" },
        { "otp", """{"ttlSeconds":300,"maxAttempts":5,"resendSeconds":301,"maxPerHour":5}""", "resendSeconds" },
        { "otp", """{"ttlSeconds":300,"maxAttempts":5,"resendSeconds":60,"maxPerHour":2}""", "maxPerHour" },
        { "otp", """{"ttlSeconds":300,"maxAttempts":5,"resendSeconds":60,"maxPerHour":21}""", "maxPerHour" },
    };

    [Theory]
    [MemberData(nameof(InvalidBodies))]
    public async Task OutOfRange_Returns400WithTheField(string section, string json, string field)
    {
        var admin = await factory.SuperAdminClientAsync();
        using var request = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/admin/settings/{section}") { Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json") };
        request.Headers.TryAddWithoutValidation("If-Match", "\"0\"");

        var response = await admin.SendAsync(request, Ct);

        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");
        problem.GetProperty("errors").TryGetProperty(field, out _).ShouldBeTrue(problem.GetRawText());
    }

    [Fact]
    public async Task OtpSettings_ApplyToTheNextRequestAndVerify()
    {
        var admin = await factory.SuperAdminClientAsync();
        var saved = await admin.SendJsonAsync(HttpMethod.Put, "/api/v1/admin/settings/otp", new { ttlSeconds = 300, maxAttempts = 3, resendSeconds = 30, maxPerHour = 5 }, "\"0\"");
        saved.StatusCode.ShouldBe(HttpStatusCode.OK);

        var phone = IdentityTestHelpers.RandomLocalPhone();
        var challenge = await factory.RequestOtpAsync(phone);
        challenge.GetProperty("resendAfterSeconds").GetInt32().ShouldBe(30);
        var challengeId = challenge.GetProperty("challengeId").GetGuid();
        var code = factory.Sms.LastCodeFor(IdentityTestHelpers.ToE164(phone));
        var wrong = code == "000000" ? "111111" : "000000";
        for (var i = 0; i < 3; i++)
        {
            await (await factory.VerifyOtpAsync(challengeId, wrong, "device-1")).ShouldBeProblemAsync(HttpStatusCode.UnprocessableEntity, "auth.otp_invalid");
        }

        await (await factory.VerifyOtpAsync(challengeId, code, "device-1")).ShouldBeProblemAsync(HttpStatusCode.UnprocessableEntity, "auth.otp_too_many_attempts");

        using var travel = factory.Clock.Travel(TimeSpan.FromSeconds(31));
        var resend = await factory.Client().PostAsJsonAsync("/api/v1/auth/otp/request", new { phone }, Ct);
        resend.StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
