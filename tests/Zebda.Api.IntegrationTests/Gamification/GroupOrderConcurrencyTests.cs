using System.Net;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Domain.Gamification.Groups;

namespace Zebda.Api.IntegrationTests.Gamification;

/// <summary>P5 B3a AC 2, 3, 6 and 8: real parallel requests, each in its own DI scope and connection.</summary>
[Collection(ApiCollection.Name)]
public class GroupOrderConcurrencyTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<Guid> CampaignAsync() => await (await factory.SuperAdminClientAsync()).CampaignInAsync("Active");

    private Task<List<string>> ActiveGroupsAsync(Guid customerId) =>
        factory.QueryAsync(
            $"""
            SELECT m.role FROM gamification.group_order_members m JOIN gamification.group_orders g ON g.id = m.group_order_id
            WHERE m.customer_id = '{customerId}' AND m.status = 'Active' AND g.status = 'Open'
            """,
            r => r.GetString(0));

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    public async Task LastPlace_GoesToExactlyOneOfTen(int whoLeftBefore)
    {
        var people = await factory.PeopleAsync(15);
        var group = await factory.OpenGroupAsync(people[0], await CampaignAsync());
        var racers = people.Skip(5).ToList();
        foreach (var racer in racers.Take(whoLeftBefore))
        {
            (await factory.JoinGroupAsync(racer, group)).Code().ShouldBe("ok");
            (await factory.LeaveGroupAsync(racer, group)).Code().ShouldBe("ok");
        }

        foreach (var member in people.Skip(1).Take(4))
        {
            (await factory.JoinGroupAsync(member, group)).Code().ShouldBe("ok");
        }

        var results = await Task.WhenAll(racers.Select(r => Task.Run(() => factory.JoinGroupAsync(r, group), Ct)));

        results.Count(r => r.IsSuccess).ShouldBe(1);
        results.Where(r => r.IsFailure).ShouldAllBe(r => r.Error.Code == "group.full");
        (await factory.LoadGroupAsync(group.Id)).ActiveMemberCount.ShouldBe(5);
    }

    [Fact]
    public async Task OneCustomer_JoiningTwoGroups_IsInExactlyOne()
    {
        var people = await factory.PeopleAsync(12);
        var campaign = await CampaignAsync();
        var (first, second) = (await factory.OpenGroupAsync(people[0], campaign), await factory.OpenGroupAsync(people[1], campaign));

        foreach (var person in people.Skip(2))
        {
            // Five places in each group, ten people: nobody is refused because a group is full.
            var codes = (await Task.WhenAll(
                Task.Run(() => factory.JoinGroupAsync(person, first), Ct), Task.Run(() => factory.JoinGroupAsync(person, second), Ct))).Select(r => r.Code()).ToList();

            codes.ShouldBe(["ok", "group.member_of_other_group"], ignoreOrder: true);
            (await ActiveGroupsAsync(person.Id)).ShouldBe(["Member"]);
            (await factory.LeaveGroupAsync(person, codes[0] == "ok" ? first : second)).Code().ShouldBe("ok");
        }
    }

    [Fact]
    public async Task CreateAndJoinTogether_EndInExactlyOneGroup()
    {
        var people = await factory.PeopleAsync(6);
        var campaign = await CampaignAsync();
        var group = await factory.OpenGroupAsync(people[0], campaign);

        foreach (var person in people.Skip(1))
        {
            await factory.PutInCartAsync(person.Id, (Guid.CreateVersion7(), 1));

            var codes = (await Task.WhenAll(
                Task.Run(() => factory.CreateGroupAsync(person, campaign), Ct), Task.Run(() => factory.JoinGroupAsync(person, group), Ct))).Select(r => r.Code()).ToList();

            codes.ShouldBe(["ok", "group.member_of_other_group"], ignoreOrder: true);
            (await ActiveGroupsAsync(person.Id)).ShouldBe([codes[0] == "ok" ? "Organiser" : "Member"]);
            (await factory.CartAsync(person.Id)).Count.ShouldBe(codes[0] == "ok" ? 0 : 1);
        }
    }

    [Fact]
    public async Task TwoCreates_GiveOneGroup()
    {
        var campaign = await CampaignAsync();
        foreach (var person in await factory.PeopleAsync(5))
        {
            await factory.PutInCartAsync(person.Id, (Guid.CreateVersion7(), 1));

            var results = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => Task.Run(() => factory.CreateGroupAsync(person, campaign), Ct)));

            var created = results.Single(r => r.IsSuccess).Value;
            var refused = results.Single(r => r.IsFailure).Error;
            (refused.Code, refused.Extensions!["groupOrderId"]).ShouldBe(("group.already_open", created));
            (await ActiveGroupsAsync(person.Id)).ShouldBe(["Organiser"]);
        }
    }

    [Fact]
    public async Task CreateAndDeleteMe_NeverLeaveADeletedOrganiserWithAnOpenGroup()
    {
        var campaign = await CampaignAsync();
        foreach (var person in await factory.PeopleAsync(20))
        {
            await factory.PutInCartAsync(person.Id, (Guid.CreateVersion7(), 1));
            var client = factory.Client(person.Session.AccessToken);

            var create = Task.Run(() => factory.CreateGroupAsync(person, campaign), Ct);
            var delete = client.DeleteAsync("/api/v1/me", Ct);
            await Task.WhenAll(create, delete);

            var status = (await factory.QueryAsync($"SELECT status FROM identity.customers WHERE id = '{person.Id}'", r => r.GetString(0))).Single();
            if ((await create).IsSuccess)
            {
                await (await delete).ShouldBeProblemAsync(HttpStatusCode.Conflict, "profile.deletion_blocked");
                status.ShouldBe("Active");
            }
            else
            {
                (await create).Error.Code.ShouldBe("common.unauthorized");
                (await delete).StatusCode.ShouldBe(HttpStatusCode.Accepted);
                status.ShouldBe("PendingDeletion");
                (await ActiveGroupsAsync(person.Id)).ShouldBeEmpty();
                (await factory.CartAsync(person.Id)).Count.ShouldBe(1);
            }
        }
    }

    [Fact]
    public async Task DeleteMe_IsNotBlockedByAnOverdueGroup_NorForAFriend()
    {
        var (organiser, friend) = (await factory.PersonAsync(), await factory.PersonAsync());
        var group = await factory.OpenGroupAsync(organiser, await CampaignAsync());
        (await factory.JoinGroupAsync(friend, group)).Code().ShouldBe("ok");

        (await factory.Client(friend.Session.AccessToken).DeleteAsync("/api/v1/me", Ct)).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        await (await factory.Client(organiser.Session.AccessToken).DeleteAsync("/api/v1/me", Ct)).ShouldBeProblemAsync(HttpStatusCode.Conflict, "profile.deletion_blocked");
        await factory.MakeOverdueAsync(group.Id);
        (await factory.Client(organiser.Session.AccessToken).DeleteAsync("/api/v1/me", Ct)).StatusCode.ShouldBe(HttpStatusCode.Accepted);
    }

    /// <summary>The organiser changes a group item while cancelling: the cart gets the old or the new quantity, as the lock decides.</summary>
    [Fact]
    public async Task CancelAndAGroupItemChange_LoseNothing()
    {
        var admin = await factory.SuperAdminClientAsync();
        var (campaign, variant) = (await admin.CampaignInAsync("Active"), await admin.NewVariantAsync());
        var organiser = await factory.PersonAsync();
        for (var round = 0; round < 10; round++)
        {
            await factory.PutInCartAsync(organiser.Id, (variant, 2));
            var group = await factory.LoadGroupAsync((await factory.CreateGroupAsync(organiser, campaign)).Value);

            var set = Task.Run(() => factory.SetGroupItemAsync(organiser, group, variant, 5), Ct);
            var cancel = Task.Run(() => factory.CancelGroupAsync(organiser, group), Ct);
            await Task.WhenAll(set, cancel);

            (await cancel).Code().ShouldBe("ok");
            (await set).Code().ShouldBeOneOf("ok", "group.closed");
            (await factory.CartAsync(organiser.Id)).Select(l => (l.VariantId, l.Quantity)).ShouldBe([(variant, (await set).IsSuccess ? 5 : 2)]);
            var closed = await factory.LoadGroupAsync(group.Id);
            (closed.Status, closed.Items.Count).ShouldBe((GroupOrderStatus.Cancelled, 0));
            await factory.ExecuteAsync($"DELETE FROM cart.cart_items WHERE variant_id = '{variant}'");
        }
    }

    /// <summary>The organiser fills the personal cart on another phone while cancelling.</summary>
    [Fact]
    public async Task CancelAndACartChange_LoseNothing()
    {
        var admin = await factory.SuperAdminClientAsync();
        var (campaign, inGroup, inCart) = (await admin.CampaignInAsync("Active"), await admin.NewVariantAsync(), await admin.NewVariantAsync());
        var organiser = await factory.PersonAsync();
        var phone = factory.Client(organiser.Session.AccessToken);
        for (var round = 0; round < 10; round++)
        {
            await factory.PutInCartAsync(organiser.Id, (inGroup, 2));
            var group = await factory.LoadGroupAsync((await factory.CreateGroupAsync(organiser, campaign)).Value);

            var cancel = Task.Run(() => factory.CancelGroupAsync(organiser, group), Ct);
            await Task.WhenAll(cancel, phone.SetItemOkAsync(inCart, 3));

            (await cancel).Code().ShouldBe("ok");
            (await factory.CartAsync(organiser.Id)).Select(l => (l.VariantId, l.Quantity)).ShouldBe([(inGroup, 2), (inCart, 3)], ignoreOrder: true);
            await factory.ExecuteAsync($"DELETE FROM cart.cart_items WHERE variant_id IN ('{inGroup}', '{inCart}')");
        }
    }
}
