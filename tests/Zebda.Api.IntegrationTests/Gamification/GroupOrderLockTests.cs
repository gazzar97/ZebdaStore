using System.Globalization;
using Npgsql;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Domain.Common;
using Zebda.Domain.Gamification.Groups;

namespace Zebda.Api.IntegrationTests.Gamification;

/// <summary>
/// P5 B3a, review finding F1: what a command must read after its lock. Without chance: the test holds the row, the command waits for
/// it, and must then answer for what was committed, or what time it became, while it waited.
/// </summary>
[Collection(ApiCollection.Name)]
public class GroupOrderLockTests(ZebdaApiFactory factory)
{
    private const string CustomerLock = "identity.customers%FOR UPDATE";
    private const string GroupLock = "gamification.group_orders%FOR UPDATE";
    private const string CartLock = "cart.carts%FOR UPDATE";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<Guid> CampaignAsync() => await (await factory.SuperAdminClientAsync()).CampaignInAsync("Active");

    /// <param name="hold">Locks the row, and may change data that the command sees only after the commit.</param>
    /// <param name="waitsFor">The statement in which the command must be blocked.</param>
    private async Task<string> CodeAfterWaitingAsync<TResult>(string hold, string waitsFor, Func<Task<TResult>> command, Action? whileWaiting = null)
        where TResult : Result
    {
        await using var connection = new NpgsqlConnection(factory.ConnectionString);
        await connection.OpenAsync(Ct);
        await using var transaction = await connection.BeginTransactionAsync(Ct);
        await using (var statement = new NpgsqlCommand(hold, connection, transaction))
        {
            await statement.ExecuteNonQueryAsync(Ct);
        }

        var running = Task.Run(command, Ct);
        await factory.WaitForLockWaitersAsync(1, waitsFor);
        whileWaiting?.Invoke();
        await transaction.CommitAsync(Ct);
        return (await running).Code();
    }

    private static string HoldCustomer(GroupPerson person) => $"SELECT 1 FROM identity.customers WHERE id = '{person.Id}' FOR UPDATE";

    private static string HoldGroup(GroupOrder group) => $"SELECT 1 FROM gamification.group_orders WHERE id = '{group.Id}' FOR UPDATE";

    /// <summary>Only the lock: after an update of the row, the <c>INSERT … ON CONFLICT</c> of cancel would wait instead of its lock.</summary>
    private static string HoldCart(GroupPerson person) => $"SELECT 1 FROM cart.carts WHERE customer_id = '{person.Id}' FOR UPDATE";

    /// <summary>AC 6: <c>DELETE /me</c>, or the block by an admin, comes first.</summary>
    [Theory]
    [InlineData("create", "status = 'PendingDeletion', deletion_requested_at = now()", "common.unauthorized")]
    [InlineData("join", "status = 'PendingDeletion', deletion_requested_at = now()", "common.unauthorized")]
    [InlineData("create", "status = 'Blocked'", "customer.blocked")]
    [InlineData("join", "status = 'Blocked'", "customer.blocked")]
    public async Task TheAccount_IsReadAfterTheCustomerLock(string command, string change, string expected)
    {
        var campaign = await CampaignAsync();
        var (organiser, person) = (await factory.PersonAsync(), await factory.PersonAsync());
        var group = await factory.OpenGroupAsync(organiser, campaign);
        await factory.PutInCartAsync(person.Id, (Guid.CreateVersion7(), 1));

        var code = await CodeAfterWaitingAsync(
            $"UPDATE identity.customers SET {change} WHERE id = '{person.Id}'",
            CustomerLock,
            () => command == "create" ? factory.CreateGroupAsync(person, campaign) : factory.JoinGroupAsync(person, group));

        code.ShouldBe(expected);
    }

    /// <summary>The organiser cancels the group, or removes the person, while the join waits: the answer is that of the new state.</summary>
    [Theory]
    [InlineData("UPDATE gamification.group_orders SET status = 'Cancelled', closed_at = now() WHERE id = '{0}'", "group.closed")]
    [InlineData("UPDATE gamification.group_order_members SET status = 'Removed' WHERE group_order_id = '{0}' AND customer_id = '{1}'", "group.member_removed")]
    public async Task TheGroup_IsReadAfterItsLock_InJoin(string change, string expected)
    {
        var (organiser, person) = (await factory.PersonAsync(), await factory.PersonAsync());
        var group = await factory.OpenGroupAsync(organiser, await CampaignAsync());
        (await factory.JoinGroupAsync(person, group)).Code().ShouldBe("ok");
        (await factory.LeaveGroupAsync(person, group)).Code().ShouldBe("ok");

        var code = await CodeAfterWaitingAsync(
            $"{HoldGroup(group)}; {string.Format(CultureInfo.InvariantCulture, change, group.Id, person.Id)}", GroupLock, () => factory.JoinGroupAsync(person, group));

        code.ShouldBe(expected);
    }

    /// <summary>AC 4 for a command that started before the end and got the group after it.</summary>
    [Theory]
    [InlineData("join")]
    [InlineData("leave")]
    [InlineData("cancel")]
    public async Task TheTime_IsTakenAfterTheGroupLock(string command)
    {
        var (organiser, member, late) = (await factory.PersonAsync(), await factory.PersonAsync(), await factory.PersonAsync());
        var group = await factory.OpenGroupAsync(organiser, await CampaignAsync());
        (await factory.JoinGroupAsync(member, group)).Code().ShouldBe("ok");
        using var frozen = factory.Clock.Freeze(group.ExpiresAt.AddSeconds(-1));

        var code = await CodeAfterWaitingAsync(
            HoldGroup(group),
            GroupLock,
            async () => command switch
            {
                "join" => await factory.JoinGroupAsync(late, group),
                "leave" => await factory.LeaveGroupAsync(member, group),
                _ => await factory.CancelGroupAsync(organiser, group),
            },
            whileWaiting: () => factory.Clock.Advance(TimeSpan.FromSeconds(1)));

        code.ShouldBe("group.expired");
        var after = await factory.LoadGroupAsync(group.Id);
        (after.Status, after.ActiveMemberCount, after.Items.Count).ShouldBe((GroupOrderStatus.Open, 1, 1));
    }

    /// <summary>No group starts after the end of the campaign.</summary>
    [Fact]
    public async Task TheTime_IsTakenAfterTheCustomerLock_InCreate()
    {
        var campaign = await CampaignAsync();
        var person = await factory.PersonAsync();
        await factory.PutInCartAsync(person.Id, (Guid.CreateVersion7(), 1));
        var endsAt = (await factory.QueryAsync($"SELECT ends_at FROM gamification.campaigns WHERE id = '{campaign}'", r => r.GetFieldValue<DateTimeOffset>(0))).Single();
        using var frozen = factory.Clock.Freeze(endsAt.AddSeconds(-1));

        var code = await CodeAfterWaitingAsync(
            HoldCustomer(person), CustomerLock, () => factory.CreateGroupAsync(person, campaign), whileWaiting: () => factory.Clock.Advance(TimeSpan.FromSeconds(1)));

        code.ShouldBe("campaign.not_active");
    }

    /// <summary>The cart was emptied meanwhile, for example by a checkout: its lines must not be sold and also moved.</summary>
    [Fact]
    public async Task TheCart_IsReadAfterItsLock_InCreate()
    {
        var campaign = await CampaignAsync();
        var person = await factory.PersonAsync();
        await factory.PutInCartAsync(person.Id, (Guid.CreateVersion7(), 1));

        var code = await CodeAfterWaitingAsync(
            $"{HoldCart(person)}; DELETE FROM cart.cart_items i USING cart.carts c WHERE c.id = i.cart_id AND c.customer_id = '{person.Id}'",
            CartLock,
            () => factory.CreateGroupAsync(person, campaign));

        code.ShouldBe("checkout.cart_empty");
    }

    /// <summary>AC 8: the same product is changed in the cart while it comes back from the group.</summary>
    [Fact]
    public async Task TheCart_IsReadAfterItsLock_InCancel()
    {
        var organiser = await factory.PersonAsync();
        var variant = Guid.CreateVersion7();
        await factory.PutInCartAsync(organiser.Id, (variant, 2));
        var group = await factory.LoadGroupAsync((await factory.CreateGroupAsync(organiser, await CampaignAsync())).Value);
        await factory.PutInCartAsync(organiser.Id, (variant, 1));

        var code = await CodeAfterWaitingAsync(
            $"{HoldCart(organiser)}; UPDATE cart.cart_items SET quantity = 7 WHERE variant_id = '{variant}'", CartLock, () => factory.CancelGroupAsync(organiser, group));

        code.ShouldBe("ok");
        (await factory.CartAsync(organiser.Id)).Select(l => (l.VariantId, l.Quantity)).ShouldBe([(variant, 9)]);
    }
}
