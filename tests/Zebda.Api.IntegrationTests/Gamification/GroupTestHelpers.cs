using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Application.Abstractions;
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

/// <summary>The commands have no endpoint yet: each call resolves its handler in its own DI scope, as a request does.</summary>
internal static class GroupTestHelpers
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static async Task<TResult> HandleAsync<TCommand, TResult>(this IServiceProvider services, TCommand command)
    {
        await using var scope = services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ICommandHandler<TCommand, TResult>>().HandleAsync(command, Ct);
    }

    public static async Task<GroupPerson> PersonAsync(this ZebdaApiFactory factory) => new(await factory.SignInCompleteCustomerAsync());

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

    /// <summary><c>MemberLeft {"lines": 2}</c>, oldest first.</summary>
    public static Task<List<string>> EventsAsync(this ZebdaApiFactory factory, Guid groupId) =>
        factory.QueryAsync($"SELECT type || ' ' || data::text FROM gamification.gamification_events WHERE group_order_id = '{groupId}' ORDER BY created_at, id", r => r.GetString(0));

    public static string Code(this Result result) => result.IsSuccess ? "ok" : result.Error.Code;
}
