using System.Net;
using System.Net.Http.Json;
using Zebda.Api.IntegrationTests.Infrastructure;

namespace Zebda.Api.IntegrationTests.Pricing;

/// <summary>P3 AC 12: admin promo codes — generation, normalisation, uniqueness, code changes, validation, lifecycle, audit.</summary>
[Collection(ApiCollection.Name)]
public class AdminPromoCodesTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string Code() => "C" + Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();

    [Fact]
    public async Task Create_WithoutCode_GeneratesEightCharactersOfTheAlphabet()
    {
        var admin = await factory.SuperAdminClientAsync();

        var created = await admin.CreatePromoCodeAsync(PricingTestHelpers.PromoCodeBody());

        var code = created.GetProperty("code").GetString()!;
        code.Length.ShouldBe(8);
        code.ShouldAllBe(c => "ABCDEFGHJKLMNPQRSTUVWXYZ23456789".Contains(c));
        created.GetProperty("timesRedeemed").GetInt32().ShouldBe(0);
        created.GetProperty("status").GetString().ShouldBe("Draft");
        var audit = await factory.QueryAsync($"SELECT action FROM platform.audit_logs WHERE entity_id = '{created.GetProperty("id").GetGuid()}'", r => r.GetString(0));
        audit.ShouldBe(["promo_code.create"]);
    }

    [Fact]
    public async Task Code_IsStoredUpperCase_AndUniqueInAnyCase()
    {
        var admin = await factory.SuperAdminClientAsync();
        var code = Code();

        var created = await admin.CreatePromoCodeAsync(PricingTestHelpers.PromoCodeBody(code: code.ToLowerInvariant()));
        created.GetProperty("code").GetString().ShouldBe(code);

        var duplicate = await admin.PostAsJsonAsync("/api/v1/admin/promo-codes", PricingTestHelpers.PromoCodeBody(code: code.ToLowerInvariant()), Ct);
        await duplicate.ShouldBeProblemAsync(HttpStatusCode.Conflict, "pricing.code_taken");
    }

    [Theory]
    [InlineData("AB", "code")]
    [InlineData("ZEBDA-10", "code")]
    public async Task InvalidCode_Returns400(string code, string field)
    {
        var admin = await factory.SuperAdminClientAsync();

        var response = await admin.PostAsJsonAsync("/api/v1/admin/promo-codes", PricingTestHelpers.PromoCodeBody(code: code), Ct);

        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");
        problem.GetProperty("errors").TryGetProperty(field, out _).ShouldBeTrue();
    }

    [Fact]
    public async Task UsageLimits_AreValidated()
    {
        var admin = await factory.SuperAdminClientAsync();

        var perCustomer = await admin.PostAsJsonAsync("/api/v1/admin/promo-codes", PricingTestHelpers.PromoCodeBody(usageLimitPerCustomer: 0), Ct);
        (await perCustomer.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed")).GetProperty("errors").TryGetProperty("usageLimitPerCustomer", out _).ShouldBeTrue();

        var total = await admin.PostAsJsonAsync("/api/v1/admin/promo-codes", PricingTestHelpers.PromoCodeBody(usageLimitTotal: 0), Ct);
        (await total.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed")).GetProperty("errors").TryGetProperty("usageLimitTotal", out _).ShouldBeTrue();
    }

    [Fact]
    public async Task CodeChange_IsAllowedOnlyWhileDraft()
    {
        var admin = await factory.SuperAdminClientAsync();
        var created = await admin.PostAsJsonAsync("/api/v1/admin/promo-codes", PricingTestHelpers.PromoCodeBody(code: Code()), Ct);
        var id = (await created.JsonAsync()).GetProperty("id").GetGuid();
        var renamed = Code();

        var draftChange = await admin.SendJsonAsync(HttpMethod.Put, $"/api/v1/admin/promo-codes/{id}", PricingTestHelpers.PromoCodeBody(code: renamed), created.ETag());
        draftChange.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await draftChange.JsonAsync()).GetProperty("code").GetString().ShouldBe(renamed);

        await admin.LifecycleAsync("promo-codes", id, "activate");
        var etag = (await admin.GetAsync($"/api/v1/admin/promo-codes/{id}", Ct)).ETag();
        var activeChange = await admin.SendJsonAsync(HttpMethod.Put, $"/api/v1/admin/promo-codes/{id}", PricingTestHelpers.PromoCodeBody(code: Code()), etag);
        await activeChange.ShouldBeProblemAsync(HttpStatusCode.Conflict, "pricing.not_editable");

        var keepCode = await admin.SendJsonAsync(HttpMethod.Put, $"/api/v1/admin/promo-codes/{id}", PricingTestHelpers.PromoCodeBody(code: null, value: 2000), etag);
        keepCode.StatusCode.ShouldBe(HttpStatusCode.OK);
        var kept = await keepCode.JsonAsync();
        kept.GetProperty("code").GetString().ShouldBe(renamed);
        kept.Long("value").ShouldBe(2000);

        await (await admin.SendJsonAsync(HttpMethod.Put, $"/api/v1/admin/promo-codes/{id}", PricingTestHelpers.PromoCodeBody(), null))
            .ShouldBeProblemAsync(HttpStatusCode.PreconditionRequired, "common.precondition_required");
        await (await admin.SendJsonAsync(HttpMethod.Put, $"/api/v1/admin/promo-codes/{id}", PricingTestHelpers.PromoCodeBody(), etag))
            .ShouldBeProblemAsync(HttpStatusCode.PreconditionFailed, "common.precondition_failed");

        await admin.LifecycleAsync("promo-codes", id, "end");
        await (await admin.PostAsync($"/api/v1/admin/promo-codes/{id}/activate", null, Ct)).ShouldBeProblemAsync(HttpStatusCode.Conflict, "pricing.status_transition_invalid");
        var audit = await factory.QueryAsync($"SELECT action FROM platform.audit_logs WHERE entity_id = '{id}'", r => r.GetString(0));
        audit.ShouldContain("promo_code.update");
    }

    [Fact]
    public async Task List_FiltersByCodePrefix()
    {
        var admin = await factory.SuperAdminClientAsync();
        var prefix = "P" + Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
        await admin.CreatePromoCodeAsync(PricingTestHelpers.PromoCodeBody(code: prefix + "A"));
        await admin.CreatePromoCodeAsync(PricingTestHelpers.PromoCodeBody(code: prefix + "B"));

        var page = await (await admin.GetAsync($"/api/v1/admin/promo-codes?q={prefix.ToLowerInvariant()}&status=Draft", Ct)).JsonAsync();

        page.GetProperty("totalCount").GetInt32().ShouldBe(2);
        page.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("code").GetString()).ShouldBe([prefix + "B", prefix + "A"]);
    }
}
