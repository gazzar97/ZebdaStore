using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Application.Abstractions;
using Zebda.Application.Gamification;
using Zebda.Application.Gamification.Groups;
using Zebda.Domain.Common;
using Zebda.Domain.Gamification.Groups;

namespace Zebda.Api.IntegrationTests.Gamification;

/// <summary>A signed-in customer as the group commands see one.</summary>
public sealed record GroupPerson(CustomerSession Session)
{
    public Guid Id => Session.CustomerId;

    public Guid SessionId { get; } = IdentityTestHelpers.JwtPayload(Session.AccessToken).GetProperty("sid").GetGuid();
}

/// <summary>A row of <c>group_order_members</c> with the role <c>Member</c>; the customer needs no account.</summary>
internal sealed record SeedMember(
    Guid Customer,
    string? Qualification = null,
    string Status = "Active",
    string Via = "App",
    string? Ip = null,
    DateTimeOffset? JoinedAt = null,
    string? Device = null,
    Guid? Id = null);

/// <summary>
/// The commands without HTTP: each call resolves its handler in its own DI scope, as a request does. The endpoints are tested in
/// <see cref="GroupOrderEndpointsTests"/> and, for join, in <see cref="GroupInviteEndpointsTests"/>.
/// </summary>
internal static class GroupTestHelpers
{
    public const string Url = "/api/v1/group-orders";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static async Task<TResult> HandleAsync<TCommand, TResult>(this IServiceProvider services, TCommand command)
    {
        await using var scope = services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ICommandHandler<TCommand, TResult>>().HandleAsync(command, Ct);
    }

    public static async Task<GroupPerson> PersonAsync(this ZebdaApiFactory factory, string fullName = "أحمد علي") =>
        new(await factory.SignInCompleteCustomerAsync(fullName));

    public static HttpClient ClientOf(this ZebdaApiFactory factory, GroupPerson person, string? ip = null) => factory.Client(person.Session.AccessToken, ip);

    /// <summary><c>GET /group-orders/{id}</c>.</summary>
    public static async Task<JsonElement> GroupAsync(this HttpClient client, Guid id)
    {
        var response = await client.GetAsync($"{Url}/{id}", Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        return await response.JsonAsync();
    }

    public static async Task<JsonElement> OkAsync(Task<HttpResponseMessage> call, HttpStatusCode status = HttpStatusCode.OK)
    {
        var response = await call;
        response.StatusCode.ShouldBe(status, await response.Content.ReadAsStringAsync(Ct));
        return await response.JsonAsync();
    }

    /// <summary>The status is that of docs/06 §1.1, not that of the error's type: every other code of this part is a conflict.</summary>
    public static async Task<JsonElement> RefusedAsync(Task<HttpResponseMessage> call, Error error)
    {
        var status = error.Code switch
        {
            "common.not_found" or "group.not_found" => HttpStatusCode.NotFound,
            "group.not_organiser" or "customer.blocked" or "profile.incomplete" => HttpStatusCode.Forbidden,
            _ => HttpStatusCode.Conflict,
        };
        var body = await (await call).ShouldBeProblemAsync(status, error.Code);
        body.GetProperty("title").GetString().ShouldBe(error.Title);
        ProblemAssertions.IsArabic(error.Title).ShouldBeTrue();
        return body;
    }

    public static List<JsonElement> Rows(JsonElement view) => [.. view.GetProperty("members").EnumerateArray()];

    /// <summary>Of the properties, those that are <c>null</c>.</summary>
    public static string[] Nulls(JsonElement element) => [.. element.EnumerateObject().Where(p => p.Value.ValueKind == JsonValueKind.Null).Select(p => p.Name)];

    /// <summary><c>POST /group-orders/invite/{code}/join</c>.</summary>
    public static Task<HttpResponseMessage> JoinAsync(this HttpClient client, string code) => client.PostAsync($"{Url}/invite/{code}/join", null, Ct);

    public static async Task<List<GroupPerson>> PeopleAsync(this ZebdaApiFactory factory, int count)
    {
        var people = new List<GroupPerson>();
        for (var i = 0; i < count; i++)
        {
            people.Add(await factory.PersonAsync());
        }

        return people;
    }

    public static Task<Result<Guid>> CreateGroupAsync(this ZebdaApiFactory factory, GroupPerson person, Guid campaignId, string? ip = null) =>
        factory.Services.HandleAsync<CreateGroupOrderCommand, Result<Guid>>(new(person.Id, person.SessionId, ip, campaignId));

    public static Task<Result<Guid>> JoinGroupAsync(this ZebdaApiFactory factory, GroupPerson person, GroupOrder group, string? ip = null) =>
        factory.Services.HandleAsync<JoinGroupOrderCommand, Result<Guid>>(new(person.Id, person.SessionId, ip, group.InviteCode));

    public static Task<Result> SetGroupItemAsync(this ZebdaApiFactory factory, GroupPerson person, GroupOrder group, Guid variantId, int quantity) =>
        factory.Services.HandleAsync<SetGroupItemCommand, Result>(new(person.Id, group.Id, variantId, quantity));

    public static Task<Result> LeaveGroupAsync(this ZebdaApiFactory factory, GroupPerson person, GroupOrder group) =>
        factory.Services.HandleAsync<LeaveGroupOrderCommand, Result>(new(person.Id, group.Id));

    public static Task<Result> CancelGroupAsync(this ZebdaApiFactory factory, GroupPerson person, GroupOrder group) =>
        factory.Services.HandleAsync<CancelGroupOrderCommand, Result>(new(person.Id, group.Id));

    /// <summary>A group of <paramref name="organiser"/> whose cart is filled with one line of an unknown product first.</summary>
    public static async Task<GroupOrder> OpenGroupAsync(this ZebdaApiFactory factory, GroupPerson organiser, Guid campaignId, string? ip = null)
    {
        await factory.PutInCartAsync(organiser.Id, (Guid.CreateVersion7(), 1));
        return await factory.LoadGroupAsync((await factory.CreateGroupAsync(organiser, campaignId, ip)).Value);
    }

    /// <summary>The organiser starts from a cart, the friends join and add their items.</summary>
    public static async Task<GroupOrder> FilledGroupAsync(
        this ZebdaApiFactory factory, Guid campaignId, params (GroupPerson Person, (Guid Variant, int Quantity)[] Items)[] people)
    {
        await factory.PutInCartAsync(people[0].Person.Id, people[0].Items);
        var group = await factory.LoadGroupAsync((await factory.CreateGroupAsync(people[0].Person, campaignId)).Value);
        foreach (var (person, items) in people.Skip(1))
        {
            (await factory.JoinGroupAsync(person, group)).Code().ShouldBe("ok");
            foreach (var (variant, quantity) in items)
            {
                (await factory.SetGroupItemAsync(person, group, variant, quantity)).Code().ShouldBe("ok");
            }
        }

        return group;
    }

    public static async Task<GroupOrder> LoadGroupAsync(this ZebdaApiFactory factory, Guid id)
    {
        await using var db = factory.CreateDbContext();
        return await db.GroupOrders.AsNoTracking().Include(g => g.Members).Include(g => g.Items).AsSplitQuery().SingleAsync(g => g.Id == id, Ct);
    }

    /// <summary>Straight into the tables: the cart has no foreign keys, so any product id and more than 50 lines are possible.</summary>
    public static async Task PutInCartAsync(this ZebdaApiFactory factory, Guid customerId, params (Guid VariantId, int Quantity)[] lines)
    {
        var values = lines.Select((l, i) => $"('{l.VariantId}'::uuid, {l.Quantity}, now() - interval '1 day' + interval '{i} seconds')");
        await factory.ExecuteAsync(
            $"""
            INSERT INTO cart.carts (id, customer_id, created_at, updated_at) VALUES (gen_random_uuid(), '{customerId}', now(), now()) ON CONFLICT (customer_id) DO NOTHING;
            INSERT INTO cart.cart_items (cart_id, variant_id, quantity, added_at, updated_at)
            SELECT c.id, l.v, l.q, l.t, now() FROM cart.carts c, (VALUES {string.Join(", ", values)}) l(v, q, t) WHERE c.customer_id = '{customerId}'
            """);
    }

    /// <summary>In cart order.</summary>
    public static Task<List<(Guid VariantId, int Quantity, DateTimeOffset AddedAt)>> CartAsync(this ZebdaApiFactory factory, Guid customerId) =>
        factory.QueryAsync(
            $"SELECT i.variant_id, i.quantity, i.added_at FROM cart.cart_items i JOIN cart.carts c ON c.id = i.cart_id WHERE c.customer_id = '{customerId}' ORDER BY i.added_at, i.variant_id",
            r => (r.GetGuid(0), r.GetInt32(1), r.GetFieldValue<DateTimeOffset>(2)));

    /// <summary>The group is over, but no job has closed it.</summary>
    public static Task MakeOverdueAsync(this ZebdaApiFactory factory, Guid groupId) =>
        factory.ExecuteAsync($"UPDATE gamification.group_orders SET created_at = now() - interval '3 hours', expires_at = now() - interval '1 second' WHERE id = '{groupId}'");

    /// <summary>
    /// A group straight in the tables, because nothing writes checked-out groups and rewards before B4: open without
    /// <paramref name="closedAt"/>, otherwise checked out.
    /// </summary>
    /// <param name="rewards">Status of each reward: <c>Applied</c> is an instant one, the others are credit.</param>
    public static async Task<Guid> SeedGroupAsync(
        this ZebdaApiFactory factory, Guid campaignId, Guid organiser, DateTimeOffset? closedAt, IReadOnlyList<SeedMember> members, params string[] rewards)
    {
        static string Text(object? value) => value is null ? "NULL" : $"'{value}'";

        var group = Guid.CreateVersion7();
        var created = (closedAt ?? DateTimeOffset.UtcNow).AddMinutes(-30).ToString("O");
        var (status, order) = closedAt is null ? ("Open", null) : ("CheckedOut", (Guid?)Guid.CreateVersion7());
        var rows = members.Select(m =>
            $"""
            INSERT INTO gamification.group_order_members (id, group_order_id, customer_id, role, joined_via, status, is_new_customer_at_join, qualification_status, disqualification_reason, join_device_hash, join_ip, joined_at, left_at)
            VALUES ('{m.Id ?? Guid.CreateVersion7()}', '{group}', '{m.Customer}', 'Member', '{m.Via}', '{m.Status}', true, {Text(m.Qualification)}, {Text(m.Qualification == "NotQualified" ? "ParticipationNotMet" : null)}, {Text(m.Device)}, {Text(m.Ip)}, '{m.JoinedAt?.ToString("O") ?? created}', {(m.Status == "Active" ? "NULL" : "now()")});
            """);
        var rewardRows = rewards.Select((r, i) =>
            $"""
            INSERT INTO gamification.campaign_rewards (id, campaign_id, group_order_id, order_id, beneficiary_customer_id, beneficiary_role, reward_kind, amount, status, tier_reached, created_at, updated_at)
            VALUES (gen_random_uuid(), '{campaignId}', '{group}', '{order}', '{(i == 0 ? organiser : Guid.CreateVersion7())}', '{(i == 0 ? "Organiser" : "Invitee")}', '{(r == "Applied" ? "InstantPercent" : "Credit")}', 100, '{r}', 1, now(), now());
            """);
        await factory.ExecuteAsync(
            $"""
            INSERT INTO gamification.group_orders (id, campaign_id, rules_snapshot, organiser_id, invite_code, status, expires_at, order_id, created_at, updated_at, closed_at)
            SELECT '{group}', id, rules, '{organiser}', '{new InviteCodeGenerator().Generate()}', '{status}', '{(closedAt ?? DateTimeOffset.UtcNow).AddHours(1):O}', {Text(order)}, '{created}', '{created}', {Text(closedAt?.ToString("O"))}
            FROM gamification.campaigns WHERE id = '{campaignId}';
            INSERT INTO gamification.group_order_members (id, group_order_id, customer_id, role, joined_via, status, is_new_customer_at_join, joined_at)
            VALUES (gen_random_uuid(), '{group}', '{organiser}', 'Organiser', 'App', 'Active', true, '{created}');
            {string.Join('\n', rows)}
            {string.Join('\n', rewardRows)}
            """);
        return group;
    }

    /// <summary>Items of one person, added one second after the other.</summary>
    public static Task SeedItemsAsync(this ZebdaApiFactory factory, Guid group, Guid customer, params (Guid VariantId, int Quantity)[] items) =>
        factory.ExecuteAsync(string.Join('\n', items.Select((l, i) =>
            $"""
            INSERT INTO gamification.group_order_items (group_order_id, member_id, variant_id, quantity, added_at, updated_at)
            SELECT group_order_id, id, '{l.VariantId}', {l.Quantity}, now() + interval '{i} seconds', now() FROM gamification.group_order_members WHERE group_order_id = '{group}' AND customer_id = '{customer}';
            """)));

    public static async Task<GroupData?> LoadGroupDataAsync(this IServiceProvider services, Guid group, DateTimeOffset now)
    {
        await using var scope = services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IGroupDataReader>().LoadAsync(group, now, Ct);
    }

    /// <summary>Facts and price in one scope, as a request will do it.</summary>
    public static async Task<GroupPricing> PriceGroupAsync(this IServiceProvider services, Guid group, string? promoCode = null, bool useCredit = false)
    {
        await using var scope = services.CreateAsyncScope();
        var data = await scope.ServiceProvider.GetRequiredService<IGroupDataReader>().LoadAsync(group, scope.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow(), Ct);
        return await scope.ServiceProvider.GetRequiredService<GroupPricer>().PriceAsync(data.ShouldNotBeNull(), promoCode, useCredit, Ct);
    }

    /// <summary><c>MemberLeft {"lines": 2}</c>, oldest first.</summary>
    public static Task<List<string>> EventsAsync(this ZebdaApiFactory factory, Guid groupId) =>
        factory.QueryAsync($"SELECT type || ' ' || data::text FROM gamification.gamification_events WHERE group_order_id = '{groupId}' ORDER BY created_at, id", r => r.GetString(0));

    public static string Code(this Result result) => result.IsSuccess ? "ok" : result.Error.Code;
}
