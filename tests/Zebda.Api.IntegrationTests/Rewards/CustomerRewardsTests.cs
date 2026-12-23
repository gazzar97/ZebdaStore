using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Domain.Identity;

namespace Zebda.Api.IntegrationTests.Rewards;

/// <summary>P5 A3b AC 8 and 9: <c>GET /me/rewards</c>, <c>GET /me/rewards/ledger</c> and <c>rewards</c> on <c>GET</c>/<c>PUT /me</c>.</summary>
[Collection(ApiCollection.Name)]
public class CustomerRewardsTests(ZebdaApiFactory factory)
{
    private const string Rewards = "/api/v1/me/rewards";
    private const string Ledger = "/api/v1/me/rewards/ledger";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task WithoutCredit_EverythingIsZeroOrEmpty()
    {
        var session = await factory.SignInCompleteCustomerAsync();
        await GiveAnotherCustomerCreditAsync();
        var client = factory.Client(session.AccessToken);

        var rewards = await GetAsync(client, Rewards);
        (rewards.Long("available"), rewards.Long("pending"), rewards.GetProperty("expiringSoon").GetArrayLength()).ShouldBe((0, 0, 0));
        var ledger = await GetAsync(client, Ledger);
        ledger.GetProperty("items").GetArrayLength().ShouldBe(0);
        (ledger.Long("page"), ledger.Long("pageSize"), ledger.Long("totalCount")).ShouldBe((1, 20, 0));
        await ShouldShowOnMeAsync(client, 0, 0);
    }

    [Fact]
    public async Task AvailableAndPending_AreTheCallersOwn_AndTheSameOnMe()
    {
        var session = await factory.SignInCompleteCustomerAsync();
        await GiveAnotherCustomerCreditAsync();
        using (factory.Clock.Travel(TimeSpan.FromDays(-2)))
        {
            // All before the expiry of the 900: a later ledger write would already record it.
            await factory.GiveCreditAsync(session.CustomerId, 900, days: 1);
            await factory.GiveCreditAsync(session.CustomerId, 1_500);
            await factory.AddPendingCreditAsync(session.CustomerId, 2_000);
        }

        var client = factory.Client(session.AccessToken);

        var rewards = await GetAsync(client, Rewards);

        (rewards.Long("available"), rewards.Long("pending")).ShouldBe((1_500, 2_000));
        await ShouldShowOnMeAsync(client, 1_500, 2_000);
    }

    /// <summary>Now is excluded, 14 days is included; equal dates are summed; only what is left counts; five dates at most.</summary>
    [Fact]
    public async Task ExpiringSoon_CoversFourteenDays_SummedPerDate_EarliestFirst()
    {
        var session = await factory.SignInCompleteCustomerAsync();
        await GiveAnotherCustomerCreditAsync(days: 3);
        var customer = session.CustomerId;
        var now = new DateTimeOffset(DateTimeOffset.UtcNow.UtcTicks / TimeSpan.TicksPerSecond * TimeSpan.TicksPerSecond, TimeSpan.Zero).AddSeconds(1);
        using (factory.Clock.Freeze(now.AddDays(-1)))
        {
            await factory.GiveCreditAsync(customer, 50, days: 1); // Expires exactly now.
        }

        using (factory.Clock.Freeze(now.AddSeconds(1)))
        {
            await factory.GiveCreditAsync(customer, 60, days: 14); // One second too late.
        }

        using var clock = factory.Clock.Freeze(now);
        await factory.GiveCreditAsync(customer, 500, days: 3);
        await factory.InLedgerAsync(async l => (await l.TrySpendAsync(customer, Guid.CreateVersion7(), 100, Ct)).ShouldBeTrue());
        await factory.GiveCreditAsync(customer, 200, days: 3);
        await factory.GiveCreditAsync(customer, 1_400, days: 14);
        var client = factory.Client(session.AccessToken);

        Expiring(await GetAsync(client, Rewards)).ShouldBe([(600, now.AddDays(3)), (1_400, now.AddDays(14))]);

        foreach (var days in new[] { 7, 4, 6, 5 })
        {
            await factory.GiveCreditAsync(customer, days, days);
        }

        Expiring(await GetAsync(client, Rewards)).ShouldBe(
            [(600, now.AddDays(3)), (4, now.AddDays(4)), (5, now.AddDays(5)), (6, now.AddDays(6)), (7, now.AddDays(7))]);
    }

    [Fact]
    public async Task InDebt_ShowsZero_AndTheReversalExplainsIt()
    {
        var admin = await factory.SuperAdminClientAsync();
        var variantId = await admin.NewVariantAsync();
        var buyer = await factory.NewBuyerAsync();
        var reward = await factory.GiveCreditAsync(buyer.CustomerId, 1_000);
        await buyer.CheckoutIdAsync(variantId);
        await factory.ReverseCreditAsync(reward);

        (await GetAsync(buyer.Client, Rewards)).Long("available").ShouldBe(0);
        await ShouldShowOnMeAsync(buyer.Client, 0, 0);
        var newest = (await GetAsync(buyer.Client, Ledger)).GetProperty("items")[0];
        (newest.GetProperty("type").GetString(), newest.Long("amount")).ShouldBe(("Reversed", -1_000));
        newest.GetProperty("label").GetString().ShouldBe("سحب مكافأة بعد إرجاع الطلب");
    }

    /// <summary>A real order paid from two rewards and cancelled, plus every other kind of row.</summary>
    [Fact]
    public async Task Ledger_ListsOwnRows_NewestFirst_WithLabelsOrderNumbersAndExpiry()
    {
        var admin = await factory.SuperAdminClientAsync();
        var variantId = await admin.NewVariantAsync();
        var buyer = await factory.NewBuyerAsync();
        await GiveAnotherCustomerCreditAsync();
        await factory.GiveCreditAsync(buyer.CustomerId, 500, days: 3);
        await factory.GiveCreditAsync(buyer.CustomerId, 1_000, days: 20);
        var placed = await buyer.CheckoutAsync(variantId);
        var number = placed.GetProperty("orderNumber").GetString();
        (await buyer.Client.CustomerCancelAsync(placed.GetProperty("orderId").GetGuid())).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await factory.DrainOutboxAsync();
        var voided = await factory.AddPendingCreditAsync(buyer.CustomerId, 70);
        await factory.InLedgerAsync(l => l.VoidPendingAsync([voided], Ct));

        (await admin.AdjustAsync(buyer.CustomerId, -5, "ملاحظة داخلية")).StatusCode.ShouldBe(HttpStatusCode.Created);

        var ledger = await GetAsync(buyer.Client, Ledger);

        ledger.GetRawText().ShouldNotContain("ملاحظة داخلية");
        ledger.Long("totalCount").ShouldBe(8);
        var items = ledger.GetProperty("items").EnumerateArray().ToList();
        items.Select(Describe).Take(3).ShouldBe(
        [
            ("Adjustment", "Available", -5, "تعديل من خدمة العملاء", null, false),
            ("Reversed", "Pending", -70, "إلغاء مكافأة لم تُضف بعد", null, false),
            ("Earned", "Pending", 70, "مكافأة طلب جماعي", null, false),
        ]);
        items.Skip(3).Take(2).Select(Describe).ShouldBe(
            [
                ("SpendReversed", "Available", 500, "رجوع رصيد من طلب", number, true),
                ("SpendReversed", "Available", 1_000, "رجوع رصيد من طلب", number, true),
            ],
            ignoreOrder: true);
        items.Skip(5).Select(Describe).ShouldBe(
        [
            ("Spent", "Available", -1_500, "استخدام رصيد في طلب", number, false),
            ("Earned", "Available", 1_000, "مكافأة طلب جماعي", null, true),
            ("Earned", "Available", 500, "مكافأة طلب جماعي", null, true),
        ]);

        // Each restored part has its own date: 7 days for the credit that had 3 left, the old date for the other.
        var restored = items.Skip(3).Take(2).ToDictionary(i => i.Long("amount"), i => i.GetProperty("expiresAt").GetDateTimeOffset() - i.GetProperty("createdAt").GetDateTimeOffset());
        restored[500].ShouldBe(TimeSpan.FromDays(7));
        restored[1_000].ShouldBeInRange(TimeSpan.FromDays(19.9), TimeSpan.FromDays(20));
    }

    [Fact]
    public async Task Ledger_IsPaged_AndReversalsOfZeroAreNeitherListedNorCounted()
    {
        var session = await factory.SignInCompleteCustomerAsync();
        var client = factory.Client(session.AccessToken);
        Guid expired;
        using (factory.Clock.Travel(TimeSpan.FromDays(-3)))
        {
            expired = await factory.GiveCreditAsync(session.CustomerId, 10, days: 1);
        }

        await factory.ReverseCreditAsync(expired);
        (await factory.CreditRowsAsync(session.CustomerId)).ShouldBe([("Earned", 10), ("Expired", -10), ("Reversed", 0)], ignoreOrder: true);

        // The same created_at on every row: the id decides.
        await factory.InLedgerAsync(l => l.AddPendingAsync([.. Enumerable.Range(1, 5).Select(i => new Application.Rewards.Contracts.PendingCredit(Guid.CreateVersion7(), session.CustomerId, i))], Ct));

        var pages = new List<JsonElement>();
        foreach (var page in new[] { 1, 2, 3, 4 })
        {
            var body = await GetAsync(client, $"{Ledger}?page={page}&pageSize=3");
            (body.Long("page"), body.Long("pageSize"), body.Long("totalCount")).ShouldBe((page, 3, 7));
            pages.Add(body.GetProperty("items"));
        }

        pages.Select(p => p.GetArrayLength()).ShouldBe([3, 3, 1, 0]);
        var items = pages.SelectMany(p => p.EnumerateArray()).ToList();
        items.Take(5).Select(i => i.Long("amount")).ShouldBe([1, 2, 3, 4, 5], ignoreOrder: true);
        items.Skip(5).Select(i => i.Long("amount")).ShouldBe([-10, 10]);
        var ids = items.Take(5).Select(i => i.GetProperty("id").GetString()).ToList();
        ids.ShouldBe(ids.OrderByDescending(id => id, StringComparer.Ordinal));
        items[5].GetProperty("label").GetString().ShouldBe("رصيد انتهت صلاحيته");
        (await GetAsync(client, $"{Ledger}?page={int.MaxValue}&pageSize=100")).GetProperty("items").GetArrayLength().ShouldBe(0);
    }

    [Theory]
    [InlineData("page=0", "page")]
    [InlineData("page=-1", "page")]
    [InlineData("pageSize=0", "pageSize")]
    [InlineData("pageSize=101", "pageSize")]
    public async Task Ledger_BadPaging_Is400(string query, string field)
    {
        var session = await factory.SignInCompleteCustomerAsync();

        var problem = await (await factory.Client(session.AccessToken).GetAsync($"{Ledger}?{query}", Ct))
            .ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");

        problem.GetProperty("errors").EnumerateObject().Select(e => e.Name).ShouldBe([field]);
    }

    [Theory]
    [InlineData(Rewards)]
    [InlineData(Ledger)]
    public async Task Access_NeedsAnActiveCustomerWithACompleteProfile(string url)
    {
        await (await factory.Client().GetAsync(url, Ct)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "common.unauthorized");
        await (await (await factory.SuperAdminClientAsync()).GetAsync(url, Ct)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "common.unauthorized");

        var incomplete = await factory.SignInCustomerAsync();
        var client = factory.Client(incomplete.AccessToken);
        await (await client.GetAsync(url, Ct)).ShouldBeProblemAsync(HttpStatusCode.Forbidden, "profile.incomplete");
        await factory.GiveCreditAsync(incomplete.CustomerId, 250);
        await ShouldShowOnMeAsync(client, 250, 0, put: false);

        var blocked = await factory.SignInCompleteCustomerAsync();
        await factory.SetCustomerStatusAsync(blocked.CustomerId, CustomerStatus.Blocked);
        await (await factory.Client(blocked.AccessToken).GetAsync(url, Ct)).ShouldBeProblemAsync(HttpStatusCode.Forbidden, "customer.blocked");
    }

    [Theory]
    [InlineData(Rewards)]
    [InlineData(Ledger)]
    public async Task DefaultLimiter_Is429(string url)
    {
        await using var limited = factory.WithWebHostBuilder(b => b.UseSetting("RateLimiting:Default:PermitLimit", "2"));
        var session = await factory.SignInCompleteCustomerAsync();
        var client = limited.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);
        (await client.GetAsync(url, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.GetAsync(url, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var rejected = await client.GetAsync(url, Ct);

        await rejected.ShouldBeProblemAsync(HttpStatusCode.TooManyRequests, "common.rate_limited");
        rejected.Headers.RetryAfter.ShouldNotBeNull();
    }

    private Task<Guid> GiveAnotherCustomerCreditAsync(int days = 90) => factory.GiveCreditAsync(Guid.CreateVersion7(), 9_999, days);

    private static async Task<JsonElement> GetAsync(HttpClient client, string url)
    {
        var response = await client.GetAsync(url, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        return await response.JsonAsync();
    }

    private static async Task ShouldShowOnMeAsync(HttpClient client, long available, long pending, bool put = true)
    {
        var bodies = new List<JsonElement> { await GetAsync(client, "/api/v1/me") };
        if (put)
        {
            var response = await client.PutAsJsonAsync("/api/v1/me", new { fullName = "منى حسن" }, Ct);
            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            bodies.Add(await response.JsonAsync());
        }

        foreach (var rewards in bodies.Select(b => b.GetProperty("rewards")))
        {
            (rewards.Long("available"), rewards.Long("pending")).ShouldBe((available, pending));
        }
    }

    private static List<(long Amount, DateTimeOffset ExpiresAt)> Expiring(JsonElement rewards) =>
        [.. rewards.GetProperty("expiringSoon").EnumerateArray().Select(e => (e.Long("amount"), e.GetProperty("expiresAt").GetDateTimeOffset()))];

    private static (string? Type, string? State, long Amount, string? Label, string? OrderNumber, bool Expires) Describe(JsonElement item) =>
        (
            item.GetProperty("type").GetString(),
            item.GetProperty("state").GetString(),
            item.Long("amount"),
            item.GetProperty("label").GetString(),
            item.GetProperty("orderNumber").GetString(),
            item.GetProperty("expiresAt").ValueKind != JsonValueKind.Null);
}
