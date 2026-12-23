using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Zebda.Api.IntegrationTests.Gamification;
using Zebda.Api.IntegrationTests.Infrastructure;

namespace Zebda.Api.IntegrationTests.InputHardening;

/// <summary>
/// P5 B1b, AC 5 and 6: every list with a <c>page</c> (06 §1). Each case has five rows: with fewer than five, the offset that wraps to
/// 4 shows no wrong row, and an empty list may skip the page query altogether.
/// </summary>
[Collection(ApiCollection.Name)]
public class PagedListsTests(ZebdaApiFactory factory)
{
    private const int RowCount = 5;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>The list as a URL that already has a query string, and the value of <c>Key</c> of its rows in the right order.</summary>
    private sealed record Seeded(HttpClient Client, string Url, string Key, IReadOnlyList<string> Expected);

    public static TheoryData<string> Lists =>
    [
        "products",
        "orders",
        "me/rewards/ledger",
        "admin/products",
        "admin/variants/stock-movements",
        "admin/orders",
        "admin/customers",
        "admin/customers/orders",
        "admin/customers/rewards/ledger",
        "admin/admin-users",
        "admin/audit-logs",
        "admin/promotions",
        "admin/promo-codes",
        "admin/promo-codes/redemptions",
        "admin/campaigns",
    ];

    /// <summary>With <c>int</c> arithmetic the offsets wrap to a negative number (a 500), to 4 (a row of page 1) and to a negative number.</summary>
    [Theory]
    [MemberData(nameof(Lists))]
    public async Task APageFarPastTheEnd_IsEmpty_WithTheRealTotal(string list)
    {
        var seeded = await SeedAsync(list);

        var answers = new List<string>();
        foreach (var (page, pageSize) in new[] { (21_474_838, 100), (42_949_674, 100), (int.MaxValue, 20) })
        {
            var response = await seeded.Client.GetAsync($"{seeded.Url}&page={page}&pageSize={pageSize}", Ct);
            answers.Add(response.StatusCode == HttpStatusCode.OK ? Describe(Page(await response.JsonAsync()), seeded.Key) : $"{(int)response.StatusCode}");
        }

        answers.ShouldBe(["page 21474838 of 100, total 5: ", "page 42949674 of 100, total 5: ", "page 2147483647 of 20, total 5: "]);
    }

    [Theory]
    [MemberData(nameof(Lists))]
    public async Task NormalPages_HaveTheRightRowsInOrder(string list)
    {
        var seeded = await SeedAsync(list);
        seeded.Expected.Distinct().Count().ShouldBe(RowCount);

        var answers = new List<string>();
        foreach (var page in new[] { 1, 2, 3, 4 })
        {
            var response = await seeded.Client.GetAsync($"{seeded.Url}&page={page}&pageSize=2", Ct);
            response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
            answers.Add(Describe(Page(await response.JsonAsync()), seeded.Key));
        }

        var rows = seeded.Expected;
        answers.ShouldBe(
            [$"page 1 of 2, total 5: {rows[0]} {rows[1]}", $"page 2 of 2, total 5: {rows[2]} {rows[3]}", $"page 3 of 2, total 5: {rows[4]}", "page 4 of 2, total 5: "]);
    }

    /// <summary>The admin ledger has its page in <c>entries</c>.</summary>
    private static JsonElement Page(JsonElement body) => body.TryGetProperty("entries", out var entries) ? entries : body;

    private static string Describe(JsonElement page, string key) =>
        $"page {page.Long("page")} of {page.Long("pageSize")}, total {page.Long("totalCount")}: {string.Join(' ', page.GetProperty("items").EnumerateArray().Select(i => i.GetProperty(key).ToString()))}";

    private async Task<Seeded> SeedAsync(string list)
    {
        var admin = await factory.SuperAdminClientAsync();
        var tag = Guid.NewGuid().ToString("N")[..8];
        switch (list)
        {
            case "products":
                {
                    var category = await admin.CreateCategoryIdAsync();
                    return Newest(factory.Client(), $"/api/v1/products?categoryId={category}", "id", await RowsAsync(async _ => (await admin.PublishProductAsync(category)).ProductId));
                }

            case "admin/products":
                {
                    var category = await admin.CreateCategoryIdAsync();
                    return Newest(admin, $"/api/v1/admin/products?categoryId={category}", "id", await RowsAsync(_ => admin.CreateProductAsync(category)));
                }

            case "admin/variants/stock-movements":
                {
                    var variant = await admin.CreateVariantAsync(await admin.CreateProductAsync(await admin.CreateCategoryIdAsync()));
                    var deltas = await RowsAsync(async i =>
                    {
                        (await admin.AdjustStockAsync(variant, i, "Restock")).StatusCode.ShouldBe(HttpStatusCode.OK);
                        return i;
                    });
                    return Newest(admin, $"/api/v1/admin/variants/{variant}/stock-movements?", "delta", deltas);
                }

            case "orders":
            case "admin/orders":
            case "admin/customers/orders":
                {
                    var buyer = await factory.NewBuyerAsync();
                    var variant = await admin.NewVariantAsync();
                    var orders = await RowsAsync(_ => buyer.CheckoutIdAsync(variant));
                    return list switch
                    {
                        "orders" => Newest(buyer.Client, "/api/v1/orders?", "id", orders),
                        "admin/orders" => Newest(admin, $"/api/v1/admin/orders?customerId={buyer.CustomerId}", "id", orders),
                        _ => Newest(admin, $"/api/v1/admin/customers/{buyer.CustomerId}/orders?", "id", orders),
                    };
                }

            case "me/rewards/ledger":
            case "admin/customers/rewards/ledger":
                {
                    var customer = await factory.SignInCompleteCustomerAsync();
                    var amounts = await RowsAsync(async i =>
                    {
                        await factory.GiveCreditAsync(customer.CustomerId, i * 100);
                        return i * 100;
                    });
                    return list == "me/rewards/ledger"
                        ? Newest(factory.Client(customer.AccessToken), "/api/v1/me/rewards/ledger?", "amount", amounts)
                        : Newest(admin, $"/api/v1/admin/customers/{customer.CustomerId}/rewards/ledger?", "amount", amounts);
                }

            case "admin/customers":
                return Newest(admin, $"/api/v1/admin/customers?q={tag}", "id", await RowsAsync(async _ => (await factory.SignInCompleteCustomerAsync($"عميل {tag}")).CustomerId));

            case "admin/admin-users":
                {
                    var role = await factory.RoleIdAsync("OrdersManager");
                    var users = await RowsAsync(async i =>
                    {
                        var response = await admin.PostAsJsonAsync("/api/v1/admin/admin-users", new { email = $"{tag}-{i}@zebda.test", fullName = "موظف", roleIds = new[] { role } }, Ct);
                        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync(Ct));
                        return (await response.JsonAsync()).GetProperty("adminUser").GetProperty("id").GetGuid();
                    });
                    return new(admin, $"/api/v1/admin/admin-users?q={tag}", "id", users);
                }

            case "admin/audit-logs":
                {
                    var session = await factory.SignInSuperAdminAsync();
                    var author = factory.Client(session.AccessToken);
                    return Newest(admin, $"/api/v1/admin/audit-logs?adminUserId={session.Account.Id}&action=category.create", "entityId", await RowsAsync(_ => author.CreateCategoryIdAsync()));
                }

            case "admin/promotions":
                return Newest(
                    admin,
                    $"/api/v1/admin/promotions?q={tag}",
                    "id",
                    await RowsAsync(async i => (await admin.CreatePromotionAsync(PricingTestHelpers.PromotionBody(name: $"عرض {tag} {i}"))).GetProperty("id").GetGuid()));

            case "admin/promo-codes":
                return Newest(
                    admin,
                    $"/api/v1/admin/promo-codes?q={tag}",
                    "id",
                    await RowsAsync(async i => (await admin.CreatePromoCodeAsync(PricingTestHelpers.PromoCodeBody(code: $"{tag}{i}"))).GetProperty("id").GetGuid()));

            case "admin/promo-codes/redemptions":
                {
                    var created = await admin.CreatePromoCodeAsync(PricingTestHelpers.PromoCodeBody(value: 500, usageLimitPerCustomer: RowCount));
                    var codeId = created.GetProperty("id").GetGuid();
                    await admin.LifecycleAsync("promo-codes", codeId, "activate");
                    var buyer = await factory.NewBuyerAsync();
                    var variant = await admin.NewVariantAsync();
                    var orders = await RowsAsync(_ => buyer.CheckoutIdAsync(variant, promoCode: created.GetProperty("code").GetString()));
                    return Newest(admin, $"/api/v1/admin/promo-codes/{codeId}/redemptions?", "orderId", orders);
                }

            case "admin/campaigns":
                return Newest(
                    admin,
                    $"{CampaignTestHelpers.Url}?q={tag}",
                    "id",
                    await RowsAsync(i => admin.CampaignInAsync("Draft", CampaignTestHelpers.Body(name: $"حملة {tag} {i}"))));

            default:
                throw new ArgumentOutOfRangeException(nameof(list), list, null);
        }
    }

    private static Seeded Newest(HttpClient client, string url, string key, IReadOnlyList<string> oldestFirst) => new(client, url, key, [.. oldestFirst.Reverse()]);

    /// <summary>Creates the rows one after the other and returns what identifies each, oldest first.</summary>
    private static async Task<List<string>> RowsAsync<T>(Func<int, Task<T>> create)
    {
        var rows = new List<string>();
        for (var i = 1; i <= RowCount; i++)
        {
            rows.Add((await create(i))!.ToString()!);
        }

        return rows;
    }
}
