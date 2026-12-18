using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Application.Notifications;
using Zebda.Domain.Identity;

namespace Zebda.Api.IntegrationTests.Notifications;

/// <summary>
/// P4 Part B AC 5 (B4): <c>GET /me/notifications</c> and <c>POST /me/notifications/read</c> (06 §2.2) — newest 50,
/// newest first, unread count over every row, own rows only, mark read by ids or all, request shape, auth.
/// </summary>
[Collection(ApiCollection.Name)]
public class NotificationsEndpointsTests(ZebdaApiFactory factory)
{
    private const string ListPath = "/api/v1/me/notifications";
    private const string ReadPath = "/api/v1/me/notifications/read";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed record Seeded(Guid Id, DateTimeOffset CreatedAt, bool Read, Guid OrderId);

    /// <summary>Inserts one row per entry of <paramref name="ages"/> (minutes before now); every row in <paramref name="readEvery"/>-th position is read.</summary>
    private async Task<List<Seeded>> SeedAsync(Guid customerId, IReadOnlyList<int> ages, int readEvery = 0)
    {
        var now = factory.Clock.GetUtcNow();
        var rows = ages.Select((minutes, index) => new Seeded(
                Guid.CreateVersion7(),
                now.AddMinutes(-minutes),
                readEvery > 0 && index % readEvery == 0,
                Guid.CreateVersion7()))
            .ToList();

        var values = rows.Select(r =>
        {
            var readAt = r.Read ? $"'{r.CreatedAt.AddSeconds(30).ToString("O", CultureInfo.InvariantCulture)}'" : "NULL";
            return $$"""
                ('{{r.Id}}', '{{customerId}}', 'OrderStatus', 'تحديث طلبك ZB-260042', 'طلبك في الطريق', '{"deepLink": "/orders/{{r.OrderId}}", "orderId": "{{r.OrderId}}"}',
                 'endpoint-probe:{{r.Id}}', {{readAt}}, 'Sent', '{{r.CreatedAt.ToString("O", CultureInfo.InvariantCulture)}}')
                """;
        });
        await factory.ExecuteAsync(
            "INSERT INTO notifications.notifications (id, customer_id, type, title, body, data, dedupe_key, read_at, push_status, created_at) VALUES "
            + string.Join(",\n", values));
        return rows;
    }

    private async Task<Dictionary<Guid, DateTimeOffset?>> ReadAtAsync(Guid customerId) =>
        (await factory.QueryAsync(
            $"SELECT id, read_at FROM notifications.notifications WHERE customer_id = '{customerId}'",
            r => (Id: r.GetGuid(0), ReadAt: r.IsDBNull(1) ? (DateTimeOffset?)null : r.GetFieldValue<DateTimeOffset>(1))))
        .ToDictionary(x => x.Id, x => x.ReadAt);

    private static Task<HttpResponseMessage> MarkReadAsync(HttpClient client, object body) => client.PostAsJsonAsync(ReadPath, body, Ct);

    [Fact]
    public async Task List_ReturnsTheNewest50Of60_NewestFirst_WithTheUnreadCountOfAll60_OwnRowsOnly()
    {
        var customer = await factory.SignInCompleteCustomerAsync();
        var other = await factory.SignInCompleteCustomerAsync();
        // 60 rows, inserted in shuffled age order so the result order comes from created_at, not insertion; every 3rd is read.
        var ages = Enumerable.Range(1, 60).Select(i => (i * 37) % 61).ToList();
        var own = await SeedAsync(customer.CustomerId, ages, readEvery: 3);
        await SeedAsync(other.CustomerId, [0, 1, 2]);

        var response = await factory.Client(customer.AccessToken).GetAsync(ListPath, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await response.JsonAsync();
        body.GetProperty("unreadCount").GetInt32().ShouldBe(own.Count(r => !r.Read));
        own.Count(r => !r.Read).ShouldBe(40);
        var items = body.GetProperty("items").EnumerateArray().ToList();
        var expected = own.OrderByDescending(r => r.CreatedAt).Take(50).ToList();
        items.Select(i => i.GetProperty("id").GetGuid()).ShouldBe(expected.Select(r => r.Id));
        foreach (var (item, row) in items.Zip(expected))
        {
            item.GetProperty("type").GetString().ShouldBe("OrderStatus");
            item.GetProperty("title").GetString().ShouldBe("تحديث طلبك ZB-260042");
            item.GetProperty("body").GetString().ShouldBe("طلبك في الطريق");
            item.GetProperty("isRead").GetBoolean().ShouldBe(row.Read);
            item.GetProperty("createdAt").GetDateTimeOffset().ShouldBe(row.CreatedAt, TimeSpan.FromMilliseconds(1));
            var deepLink = item.GetProperty("deepLink").GetString();
            deepLink.ShouldBe($"/orders/{row.OrderId}");
            NotificationDeepLinks.IsAllowed(deepLink).ShouldBeTrue(deepLink);
            item.EnumerateObject().Select(p => p.Name)
                .ShouldBe(["id", "type", "title", "body", "deepLink", "isRead", "createdAt"], ignoreOrder: true);
        }
    }

    [Fact]
    public async Task List_RowsWithTheSameCreatedAt_AreOrderedByIdDescending()
    {
        var customer = await factory.SignInCompleteCustomerAsync();
        // Four rows share one created_at (one "now" per seed); PostgreSQL orders uuid bytewise, i.e. by the canonical text.
        var tied = await SeedAsync(customer.CustomerId, [7, 7, 7, 7]);
        var newer = (await SeedAsync(customer.CustomerId, [1])).Single();

        var body = await (await factory.Client(customer.AccessToken).GetAsync(ListPath, Ct)).JsonAsync();

        var expected = new[] { newer.Id }
            .Concat(tied.Select(r => r.Id).OrderByDescending(id => id.ToString("D"), StringComparer.Ordinal));
        body.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetGuid()).ShouldBe(expected);
    }

    [Fact]
    public async Task List_WithoutNotifications_IsEmpty()
    {
        var customer = await factory.SignInCompleteCustomerAsync();

        var body = await (await factory.Client(customer.AccessToken).GetAsync(ListPath, Ct)).JsonAsync();

        body.GetProperty("items").GetArrayLength().ShouldBe(0);
        body.GetProperty("unreadCount").GetInt32().ShouldBe(0);
    }

    [Fact]
    public async Task ReadByIds_MarksOwnUnreadRowsOnly_KeepsReadAt_IgnoresOthersAndUnknown_Idempotently()
    {
        var customer = await factory.SignInCompleteCustomerAsync();
        var other = await factory.SignInCompleteCustomerAsync();
        var own = await SeedAsync(customer.CustomerId, [1, 2, 3, 4], readEvery: 4); // [0] read, [1..3] unread
        var foreign = (await SeedAsync(other.CustomerId, [1])).Single();
        var alreadyRead = own[0];
        var before = await ReadAtAsync(customer.CustomerId);
        var client = factory.Client(customer.AccessToken);
        var start = factory.Clock.GetUtcNow();

        var response = await MarkReadAsync(client, new { ids = new[] { own[1].Id, alreadyRead.Id, foreign.Id, Guid.CreateVersion7() } });

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await response.Content.ReadAsStringAsync(Ct)).ShouldBeEmpty();
        var after = await ReadAtAsync(customer.CustomerId);
        var marked = after[own[1].Id].ShouldNotBeNull();
        marked.ShouldBeInRange(start.AddSeconds(-1), factory.Clock.GetUtcNow().AddSeconds(1));
        after[alreadyRead.Id].ShouldBe(before[alreadyRead.Id]);
        after[own[2].Id].ShouldBeNull();
        after[own[3].Id].ShouldBeNull();
        (await ReadAtAsync(other.CustomerId))[foreign.Id].ShouldBeNull();

        // Idempotent: the same request again is 204 and keeps the first read time.
        using (factory.Clock.Travel(TimeSpan.FromMinutes(5)))
        {
            (await MarkReadAsync(client, new { ids = new[] { own[1].Id } })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        (await ReadAtAsync(customer.CustomerId))[own[1].Id].ShouldBe(marked);
        (await (await client.GetAsync(ListPath, Ct)).JsonAsync()).GetProperty("unreadCount").GetInt32().ShouldBe(2);
    }

    [Fact]
    public async Task ReadAll_MarksEveryOwnRow_AndLeavesOtherCustomersUntouched()
    {
        var customer = await factory.SignInCompleteCustomerAsync();
        var other = await factory.SignInCompleteCustomerAsync();
        var own = await SeedAsync(customer.CustomerId, Enumerable.Range(1, 55).ToList(), readEvery: 5);
        await SeedAsync(other.CustomerId, [1, 2]);
        var before = await ReadAtAsync(customer.CustomerId);
        var client = factory.Client(customer.AccessToken);

        (await MarkReadAsync(client, new { all = true })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var after = await ReadAtAsync(customer.CustomerId);
        after.Values.ShouldAllBe(readAt => readAt != null);
        foreach (var row in own.Where(r => r.Read))
        {
            after[row.Id].ShouldBe(before[row.Id]);
        }

        (await ReadAtAsync(other.CustomerId)).Values.ShouldAllBe(readAt => readAt == null);
        var list = await (await client.GetAsync(ListPath, Ct)).JsonAsync();
        list.GetProperty("unreadCount").GetInt32().ShouldBe(0);
        list.GetProperty("items").EnumerateArray().ShouldAllBe(i => i.GetProperty("isRead").GetBoolean());
        (await MarkReadAsync(client, new { all = true })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    public static TheoryData<string> InvalidBodies => new()
    {
        """{ "ids": ["0193e0a1-0000-7000-8000-000000000001"], "all": true }""",
        """{ "ids": [], "all": true }""",
        """{}""",
        """{ "all": false }""",
        """{ "ids": null, "all": null }""",
        """{ "ids": [] }""",
        "{ \"ids\": [" + string.Join(", ", Enumerable.Range(0, 51).Select(_ => $"\"{Guid.CreateVersion7()}\"")) + "] }",
    };

    [Theory]
    [MemberData(nameof(InvalidBodies))]
    public async Task Read_WithoutExactlyOneOfIdsOrAll_OrWithMoreThan50Ids_Is400OnIds(string json)
    {
        var customer = await factory.SignInCompleteCustomerAsync();
        var row = (await SeedAsync(customer.CustomerId, [1])).Single();

        using var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");
        var problem = await (await factory.Client(customer.AccessToken).PostAsync(ReadPath, content, Ct))
            .ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");

        var errors = problem.GetProperty("errors");
        errors.EnumerateObject().Select(e => e.Name).ShouldBe(["ids"]);
        ProblemAssertions.IsArabic(errors.GetProperty("ids")[0].GetString()).ShouldBeTrue();
        (await ReadAtAsync(customer.CustomerId))[row.Id].ShouldBeNull();
    }

    [Fact]
    public async Task Read_With50Ids_Is204()
    {
        var customer = await factory.SignInCompleteCustomerAsync();
        var rows = await SeedAsync(customer.CustomerId, Enumerable.Range(1, 50).ToList());

        (await MarkReadAsync(factory.Client(customer.AccessToken), new { ids = rows.Select(r => r.Id) })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await ReadAtAsync(customer.CustomerId)).Values.ShouldAllBe(readAt => readAt != null);
    }

    [Fact]
    public async Task IncompleteProfile_Gets403_OnBothEndpoints()
    {
        var incomplete = await factory.SignInCustomerAsync();
        var client = factory.Client(incomplete.AccessToken);

        await (await client.GetAsync(ListPath, Ct)).ShouldBeProblemAsync(HttpStatusCode.Forbidden, "profile.incomplete");
        await (await MarkReadAsync(client, new { all = true })).ShouldBeProblemAsync(HttpStatusCode.Forbidden, "profile.incomplete");
    }

    [Fact]
    public async Task NoToken_Gets401_OnBothEndpoints()
    {
        var client = factory.Client();

        await (await client.GetAsync(ListPath, Ct)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "common.unauthorized");
        await (await MarkReadAsync(client, new { all = true })).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "common.unauthorized");
    }

    [Fact]
    public async Task BlockedCustomer_Gets403CustomerBlocked()
    {
        var customer = await factory.SignInCompleteCustomerAsync();
        await factory.SetCustomerStatusAsync(customer.CustomerId, CustomerStatus.Blocked);
        var client = factory.Client(customer.AccessToken);

        await (await client.GetAsync(ListPath, Ct)).ShouldBeProblemAsync(HttpStatusCode.Forbidden, "customer.blocked");
        await (await MarkReadAsync(client, new { all = true })).ShouldBeProblemAsync(HttpStatusCode.Forbidden, "customer.blocked");
    }

    [Fact]
    public async Task AdminToken_IsNotACustomer()
    {
        var session = await factory.SignInSuperAdminAsync();
        var client = factory.Client(session.AccessToken);

        await (await client.GetAsync(ListPath, Ct)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "common.unauthorized");
        await (await MarkReadAsync(client, new { all = true })).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "common.unauthorized");
    }
}
