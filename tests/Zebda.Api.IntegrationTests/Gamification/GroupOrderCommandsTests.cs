using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Application.Cart.Contracts;
using Zebda.Application.Gamification;
using Zebda.Application.Gamification.Groups;
using Zebda.Application.Identity.Contracts;
using Zebda.Application.Ordering.Contracts;
using Zebda.Domain.Common;
using Zebda.Domain.Gamification.Groups;

namespace Zebda.Api.IntegrationTests.Gamification;

/// <summary>P5 B3a AC 4, 5, 7, 8 and 10–13 on PostgreSQL: what is stored, and that a refusal stores nothing.</summary>
[Collection(ApiCollection.Name)]
public class GroupOrderCommandsTests(ZebdaApiFactory factory)
{
    private const string Ip = "198.51.100.77";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<Guid> CampaignAsync() => await (await factory.SuperAdminClientAsync()).CampaignInAsync("Active");

    private Task<Result> RunAsync<TCommand>(TCommand command) => factory.Services.HandleAsync<TCommand, Result>(command);

    /// <summary>AC 7: 51 lines, one of them of a product that cannot be ordered.</summary>
    [Fact]
    public async Task Create_MovesEveryLine_InOrder()
    {
        var admin = await factory.SuperAdminClientAsync();
        var soldOut = await admin.NewVariantAsync(stock: 0);
        var organiser = await factory.PersonAsync();
        await factory.PutInCartAsync(organiser.Id, [(soldOut, 7), .. Enumerable.Range(1, 50).Select(i => (Guid.CreateVersion7(), i))]);
        var cart = await factory.CartAsync(organiser.Id);
        cart.Count.ShouldBe(51);

        var group = await factory.LoadGroupAsync((await factory.CreateGroupAsync(organiser, await CampaignAsync(), Ip)).Value);

        group.Items.Select(i => (i.VariantId, i.Quantity, i.AddedAt)).ShouldBe(cart);
        (await factory.CartAsync(organiser.Id)).ShouldBeEmpty();
        (group.Status, group.ExpiresAt - group.CreatedAt).ShouldBe((GroupOrderStatus.Open, TimeSpan.FromHours(2)));
        group.RulesSnapshot.ShouldBe((await LoadCampaignRulesAsync(group.CampaignId)));
        InviteCode.Normalize(group.InviteCode).ShouldBe(group.InviteCode);
        (await factory.EventsAsync(group.Id)).ShouldBe(["GroupCreated {\"lines\": 51}"]);
    }

    /// <summary>AC 7: every code is taken, so the handler fails after it has emptied the cart and closed the old group.</summary>
    [Fact]
    public async Task Create_ThatFails_LeavesEverythingAsItWas()
    {
        var campaign = await CampaignAsync();
        var organiser = await factory.PersonAsync();
        var old = await factory.OpenGroupAsync(organiser, campaign);
        await factory.MakeOverdueAsync(old.Id);
        await factory.PutInCartAsync(organiser.Id, (Guid.CreateVersion7(), 4));
        var cart = await factory.CartAsync(organiser.Id);
        await using var host = factory.HostWith(s =>
        {
            s.RemoveAll<IInviteCodeGenerator>();
            s.AddSingleton<IInviteCodeGenerator>(new FixedCode(old.InviteCode));
        });

        await Should.ThrowAsync<InvalidOperationException>(() =>
            host.Services.HandleAsync<CreateGroupOrderCommand, Result<Guid>>(new(organiser.Id, organiser.SessionId, null, campaign)));

        (await factory.CartAsync(organiser.Id)).ShouldBe(cart);
        var after = await factory.LoadGroupAsync(old.Id);
        (after.Status, after.Items.Count).ShouldBe((GroupOrderStatus.Open, 1));
        (await factory.EventsAsync(old.Id)).ShouldHaveSingleItem();
        (await factory.QueryAsync($"SELECT count(*) FROM gamification.group_orders WHERE organiser_id = '{organiser.Id}'", r => r.GetInt64(0))).Single().ShouldBe(1);
    }

    /// <summary>An overdue group without items and an empty cart: the refusal also takes back the closing.</summary>
    [Fact]
    public async Task Create_WithAnEmptyCart_RollsBack()
    {
        var campaign = await CampaignAsync();
        var organiser = await factory.PersonAsync();
        var old = await factory.OpenGroupAsync(organiser, campaign);
        (await RunAsync(new RemoveGroupItemCommand(organiser.Id, old.Id, old.Items[0].VariantId))).Code().ShouldBe("ok");
        await factory.MakeOverdueAsync(old.Id);

        (await factory.CreateGroupAsync(organiser, campaign)).Code().ShouldBe("checkout.cart_empty");

        (await factory.LoadGroupAsync(old.Id)).Status.ShouldBe(GroupOrderStatus.Open);
    }

    /// <summary>AC 5.</summary>
    [Fact]
    public async Task Create_ClosesTheOwnOverdueGroup_OfThisCampaignOnly()
    {
        var (campaign, otherCampaign) = (await CampaignAsync(), await CampaignAsync());
        var (organiser, friend) = (await factory.PersonAsync(), await factory.PersonAsync());
        var (rice, oil, salt) = (Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7());
        var elsewhere = await factory.OpenGroupAsync(organiser, otherCampaign);
        await factory.PutInCartAsync(organiser.Id, (rice, 600), (oil, 1));
        var old = await factory.LoadGroupAsync((await factory.CreateGroupAsync(organiser, campaign)).Value);
        (await factory.JoinGroupAsync(friend, old)).Code().ShouldBe("ok");
        await factory.MakeOverdueAsync(old.Id);
        await factory.MakeOverdueAsync(elsewhere.Id);
        await factory.PutInCartAsync(organiser.Id, (rice, 500), (salt, 2));

        var created = await factory.CreateGroupAsync(organiser, campaign);

        var closed = await factory.LoadGroupAsync(old.Id);
        (closed.Status, closed.Items.Count, closed.ClosedAt.HasValue).ShouldBe((GroupOrderStatus.Expired, 0, true));
        var group = await factory.LoadGroupAsync(created.Value);
        group.Items.Select(i => (i.VariantId, i.Quantity)).ShouldBe([(rice, 999), (oil, 1), (salt, 2)], ignoreOrder: true);
        (await factory.CartAsync(organiser.Id)).ShouldBeEmpty();
        var untouched = await factory.LoadGroupAsync(elsewhere.Id);
        (untouched.Status, untouched.Items.Count).ShouldBe((GroupOrderStatus.Open, 1));
        (await factory.EventsAsync(old.Id)).ShouldBe(
            ["GroupCreated {\"lines\": 2}", "MemberJoined {\"rejoined\": false, \"joinedVia\": \"App\"}", "Expired {\"members\": 1}"]);
    }

    /// <summary>Without them, a friend on the organiser's phone (08 §4.3) is never found.</summary>
    [Fact]
    public async Task Create_StoresThePhoneChannelAndIpOfTheOrganiser()
    {
        var organiser = new GroupPerson(await factory.SignInCustomerAsync(platform: "Web"));

        var group = await factory.OpenGroupAsync(organiser, await CampaignAsync(), "198.51.100.9");

        var stored = (await factory.QueryAsync($"SELECT encode(device_id_hash, 'hex') FROM identity.customer_devices WHERE customer_id = '{organiser.Id}'", r => r.GetString(0))).Single();
        var member = group.Members.ShouldHaveSingleItem();
        (member.JoinDeviceHash, member.JoinedVia, member.JoinIp).ShouldBe((stored, JoinChannel.Web, "198.51.100.9"));
    }

    /// <summary>The names are those of 05 §3.6, and later changes of the organiser do not reach the template.</summary>
    [Fact]
    public async Task Create_FreezesTheTemplate()
    {
        var admin = await factory.SuperAdminClientAsync();
        var campaign = await admin.CampaignInAsync("Active", CampaignTestHelpers.Body().With("rules.participation.rule", "CopyOrganiserCart"));
        var organiser = await factory.PersonAsync();
        var (rice, oil) = (await admin.NewVariantAsync(), Guid.CreateVersion7());
        await factory.PutInCartAsync(organiser.Id, (rice, 2), (oil, 7));
        var group = await factory.LoadGroupAsync((await factory.CreateGroupAsync(organiser, campaign)).Value);

        (await factory.SetGroupItemAsync(organiser, group, rice, 5)).Code().ShouldBe("ok");

        (await factory.QueryAsync($"SELECT template_items::text FROM gamification.group_orders WHERE id = '{group.Id}'", r => r.GetString(0)))
            .ShouldBe([$"[{{\"quantity\": 2, \"variantId\": \"{rice}\"}}, {{\"quantity\": 7, \"variantId\": \"{oil}\"}}]"]);
        var after = await factory.LoadGroupAsync(group.Id);
        after.TemplateItems.ShouldBe([new TemplateItem(rice, 2), new TemplateItem(oil, 7)]);
        after.FindItem(after.Members[0].Id, rice)!.Quantity.ShouldBe(5);
    }

    /// <summary>Two of them, because a search without the organiser would close one and fail with two.</summary>
    [Fact]
    public async Task Create_LeavesOverdueGroupsOfOthersAlone()
    {
        var campaign = await CampaignAsync();
        var people = await factory.PeopleAsync(3);
        var others = new[] { await factory.OpenGroupAsync(people[0], campaign), await factory.OpenGroupAsync(people[1], campaign) };
        foreach (var other in others)
        {
            await factory.MakeOverdueAsync(other.Id);
        }

        await factory.PutInCartAsync(people[2].Id, (Guid.CreateVersion7(), 1));
        (await factory.CreateGroupAsync(people[2], campaign)).Code().ShouldBe("ok");

        foreach (var other in others)
        {
            (await factory.LoadGroupAsync(other.Id)).Status.ShouldBe(GroupOrderStatus.Open);
        }
    }

    /// <summary>A group that ends exactly now is over, so it must also be closed: the unique index allows one open group.</summary>
    [Fact]
    public async Task Create_AtTheEndOfTheOwnGroup_ClosesIt()
    {
        var campaign = await CampaignAsync();
        var organiser = await factory.PersonAsync();
        var old = await factory.OpenGroupAsync(organiser, campaign);
        using var frozen = factory.Clock.Freeze(old.ExpiresAt);

        (await factory.CreateGroupAsync(organiser, campaign)).Code().ShouldBe("ok");

        (await factory.LoadGroupAsync(old.Id)).Status.ShouldBe(GroupOrderStatus.Expired);
    }

    [Fact]
    public async Task ACancelledGroup_DoesNotBlockTheDeletionOfTheAccount()
    {
        var organiser = await factory.PersonAsync();
        var group = await factory.OpenGroupAsync(organiser, await CampaignAsync());
        (await factory.CancelGroupAsync(organiser, group)).Code().ShouldBe("ok");

        (await factory.Client(organiser.Session.AccessToken).DeleteAsync("/api/v1/me", Ct)).StatusCode.ShouldBe(HttpStatusCode.Accepted);
    }

    /// <summary>100,000 per member: 3 × 40,000 is too much, 3 × 20,000 would not be.</summary>
    [Fact]
    public async Task TheSpendLimit_UsesThePriceOfNow_NotOfTheStart()
    {
        var admin = await factory.SuperAdminClientAsync();
        var (campaign, variant) = (await admin.CampaignInAsync("Active"), await admin.NewVariantAsync(price: 40_000, salePrice: 20_000));
        var (organiser, member) = (await factory.PersonAsync(), await factory.PersonAsync());
        var group = await factory.OpenGroupAsync(organiser, campaign);
        (await factory.JoinGroupAsync(member, group)).Code().ShouldBe("ok");
        await factory.ExecuteAsync($"UPDATE catalog.product_variants SET sale_starts_at = now() - interval '1 day', sale_ends_at = now() + interval '30 minutes' WHERE id = '{variant}'");
        (await factory.SetGroupItemAsync(member, group, variant, 2)).Code().ShouldBe("ok");

        using var later = factory.Clock.Travel(TimeSpan.FromMinutes(31));

        (await factory.SetGroupItemAsync(member, group, variant, 3)).Code().ShouldBe("group.member_spend_limit");
    }

    /// <summary>AC 4: at exactly <c>expiresAt</c>, with the row still <c>Open</c>, and one microsecond earlier.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TheEnd_IsExact(bool atTheEnd)
    {
        var admin = await factory.SuperAdminClientAsync();
        var (campaign, variant) = (await admin.CampaignInAsync("Active"), await admin.NewVariantAsync());
        var people = await factory.PeopleAsync(5);
        var (organiser, sara, omar, mona) = (people[0], people[1], people[2], people[3]);
        await factory.PutInCartAsync(organiser.Id, (variant, 1));
        var group = await factory.LoadGroupAsync((await factory.CreateGroupAsync(organiser, campaign)).Value);
        foreach (var member in new[] { sara, omar, mona })
        {
            (await factory.JoinGroupAsync(member, group)).Code().ShouldBe("ok");
            (await factory.SetGroupItemAsync(member, group, variant, 1)).Code().ShouldBe("ok");
        }

        group = await factory.LoadGroupAsync(group.Id);
        Guid MemberId(GroupPerson person) => group.ActiveMember(person.Id)!.Id;

        using var frozen = factory.Clock.Freeze(atTheEnd ? group.ExpiresAt : group.ExpiresAt.AddMicroseconds(-1));
        string[] codes =
        [
            (await factory.JoinGroupAsync(people[4], group)).Code(),
            (await factory.SetGroupItemAsync(sara, group, variant, 2)).Code(),
            (await RunAsync(new RemoveGroupItemCommand(sara.Id, group.Id, variant))).Code(),
            (await RunAsync(new RemoveGroupMemberItemCommand(organiser.Id, group.Id, MemberId(omar), variant))).Code(),
            (await factory.LeaveGroupAsync(sara, group)).Code(),
            (await RunAsync(new RemoveGroupMemberCommand(organiser.Id, group.Id, MemberId(mona)))).Code(),
            (await factory.CancelGroupAsync(organiser, group)).Code(),
        ];

        codes.ShouldAllBe(c => c == (atTheEnd ? "group.expired" : "ok"));
        var after = await factory.LoadGroupAsync(group.Id);
        after.Status.ShouldBe(atTheEnd ? GroupOrderStatus.Open : GroupOrderStatus.Cancelled);
        after.Items.Count.ShouldBe(atTheEnd ? 4 : 0);
    }

    /// <summary>AC 8.</summary>
    [Fact]
    public async Task Cancel_PutsTheItemsBackOnce_AlsoMoreThan50_AndWithoutACart()
    {
        var campaign = await CampaignAsync();
        var organiser = await factory.PersonAsync();
        var shared = Guid.CreateVersion7();
        await factory.PutInCartAsync(organiser.Id, [(shared, 998), .. Enumerable.Range(1, 39).Select(i => (Guid.CreateVersion7(), i))]);
        var moved = await factory.CartAsync(organiser.Id);
        var group = await factory.LoadGroupAsync((await factory.CreateGroupAsync(organiser, campaign)).Value);
        await factory.PutInCartAsync(organiser.Id, [(shared, 2), .. Enumerable.Range(1, 29).Select(i => (Guid.CreateVersion7(), i))]);

        (await factory.CancelGroupAsync(organiser, group)).Code().ShouldBe("ok");
        (await factory.CancelGroupAsync(organiser, group)).Code().ShouldBe("group.closed");

        var cart = await factory.CartAsync(organiser.Id);
        cart.Count.ShouldBe(69);
        cart.Single(l => l.VariantId == shared).Quantity.ShouldBe(999);
        cart.ShouldBeSubsetOfAll(moved.Where(l => l.VariantId != shared)); // with the old added_at
        (await factory.EventsAsync(group.Id)).ShouldBe(["GroupCreated {\"lines\": 40}", "Cancelled {\"by\": \"Organiser\", \"members\": 0}"]);

        var second = await factory.LoadGroupAsync((await factory.CreateGroupAsync(organiser, campaign)).Value);
        await factory.ExecuteAsync($"DELETE FROM cart.carts WHERE customer_id = '{organiser.Id}'");
        (await factory.CancelGroupAsync(organiser, second)).Code().ShouldBe("ok");
        (await factory.CartAsync(organiser.Id)).ShouldBe(cart);
    }

    /// <summary>AC 10, and AC 13 for the events of members and items.</summary>
    [Fact]
    public async Task ItemsLeavingAndComingBack_AreStored()
    {
        var admin = await factory.SuperAdminClientAsync();
        var (campaign, variant) = (await admin.CampaignInAsync("Active"), await admin.NewVariantAsync());
        var (organiser, sara, omar) = (await factory.PersonAsync(), await factory.PersonAsync(), await factory.PersonAsync());
        var group = await factory.OpenGroupAsync(organiser, campaign, Ip);
        (await factory.JoinGroupAsync(sara, group, Ip)).Code().ShouldBe("ok");
        (await factory.JoinGroupAsync(omar, group, Ip)).Code().ShouldBe("ok");
        (await factory.SetGroupItemAsync(sara, group, variant, 1)).Code().ShouldBe("ok");
        (await factory.SetGroupItemAsync(sara, group, variant, 3)).Code().ShouldBe("ok");
        (await factory.SetGroupItemAsync(sara, group, variant, 3)).Code().ShouldBe("ok");
        (await factory.SetGroupItemAsync(omar, group, variant, 2)).Code().ShouldBe("ok");
        var before = await factory.LoadGroupAsync(group.Id);
        var (saraRow, omarRow) = (before.ActiveMember(sara.Id)!, before.ActiveMember(omar.Id)!);
        before.ItemsChangedAt.ShouldNotBeNull();

        (await RunAsync(new RemoveGroupMemberItemCommand(organiser.Id, group.Id, omarRow.Id, variant))).Code().ShouldBe("ok");
        (await factory.LeaveGroupAsync(sara, group)).Code().ShouldBe("ok");
        (await RunAsync(new RemoveGroupMemberCommand(organiser.Id, group.Id, omarRow.Id))).Code().ShouldBe("ok");
        (await RunAsync(new RemoveGroupMemberCommand(organiser.Id, group.Id, omarRow.Id))).Code().ShouldBe("ok");
        (await factory.JoinGroupAsync(omar, group)).Code().ShouldBe("group.member_removed");
        (await factory.JoinGroupAsync(sara, group)).Code().ShouldBe("ok");

        var after = await factory.LoadGroupAsync(group.Id);
        after.Members.Count.ShouldBe(3);
        var again = after.ActiveMember(sara.Id)!;
        (again.Id, after.Members[^1].Id, again.LeftAt, again.JoinIp).ShouldBe((saraRow.Id, saraRow.Id, null, null));
        again.JoinedAt.ShouldBeGreaterThan(saraRow.JoinedAt);
        (after.FindMember(omarRow.Id)!.Status, after.ActiveMemberCount).ShouldBe((GroupMemberStatus.Removed, 1));
        after.Items.ShouldHaveSingleItem().MemberId.ShouldBe(after.ActiveMember(organiser.Id)!.Id);
        after.ItemsChangedAt.ShouldBe(before.ItemsChangedAt);

        string Changed(int from, int to, string by) => $"ItemsChanged {{\"by\": \"{by}\", \"to\": {to}, \"from\": {from}, \"variantId\": \"{variant}\"}}";
        const string Joined = "MemberJoined {\"rejoined\": false, \"joinedVia\": \"App\"}";
        (await factory.EventsAsync(group.Id)).ShouldBe(
        [
            "GroupCreated {\"lines\": 1}", Joined, Joined, Changed(0, 1, "Member"), Changed(1, 3, "Member"), Changed(0, 2, "Member"), Changed(2, 0, "Organiser"),
            "MemberLeft {\"lines\": 1}", "MemberRemoved {\"lines\": 0}", "MemberJoined {\"rejoined\": true, \"joinedVia\": \"App\"}",
        ]);
        (await factory.QueryAsync(
            $"SELECT DISTINCT customer_id FROM gamification.gamification_events WHERE group_order_id = '{group.Id}' AND type IN ('ItemsChanged', 'MemberLeft') AND data->>'by' IS DISTINCT FROM 'Organiser'",
            r => r.GetGuid(0))).ShouldBe([sara.Id, omar.Id], ignoreOrder: true);

        // Nothing personal in the events or the log, although the rows of the members have it.
        string[] secrets = [Ip, saraRow.JoinDeviceHash!, sara.Session.DeviceId, sara.Session.Phone, IdentityTestHelpers.ToE164(sara.Session.Phone)];
        var log = factory.Logs.Events.Select(e => e.RenderMessage(System.Globalization.CultureInfo.InvariantCulture) + e.Exception + string.Join(' ', e.Properties.Values)).ToList();
        var events = await factory.EventsAsync(group.Id);
        secrets.ShouldAllBe(s => events.All(e => !e.Contains(s)) && log.All(l => !l.Contains(s)));
        (saraRow.JoinIp, omarRow.JoinIp).ShouldBe((Ip, Ip));
    }

    /// <summary>AC 11: the hash of an empty text would make strangers share one phone.</summary>
    [Fact]
    public async Task UnknownPhone_StaysNull_AndAKnownOneIsTheStoredHash()
    {
        var campaign = await CampaignAsync();
        var people = await factory.PeopleAsync(3);
        await factory.ExecuteAsync($"UPDATE identity.refresh_tokens SET device_id = '' WHERE customer_id IN ('{people[0].Id}', '{people[1].Id}')");
        await factory.ExecuteAsync($"UPDATE identity.refresh_tokens SET device_id = '  ' WHERE customer_id = '{people[2].Id}'");
        var group = await factory.OpenGroupAsync(people[0], campaign);
        (await factory.JoinGroupAsync(people[1], group)).Code().ShouldBe("ok");
        (await factory.JoinGroupAsync(people[2], group)).Code().ShouldBe("ok");
        (await factory.LoadGroupAsync(group.Id)).Members.Select(m => m.JoinDeviceHash).ShouldBe([null, null, null]);

        var device = "shared-" + Guid.NewGuid().ToString("N");
        var phone = new GroupPerson(await factory.SignInCustomerAsync(deviceId: device));
        var browser = new GroupPerson(await factory.SignInCustomerAsync(deviceId: device, platform: "Web"));
        var stranger = new GroupPerson(await factory.SignInCustomerAsync());
        (await factory.JoinGroupAsync(phone, group)).Code().ShouldBe("ok");
        (await factory.JoinGroupAsync(browser, group)).Code().ShouldBe("ok");

        var members = (await factory.LoadGroupAsync(group.Id)).Members;
        var stored = (await factory.QueryAsync($"SELECT encode(device_id_hash, 'hex') FROM identity.customer_devices WHERE customer_id = '{phone.Id}'", r => r.GetString(0))).Single();
        members.Skip(3).Select(m => (m.JoinDeviceHash, m.JoinedVia)).ShouldBe([(stored, JoinChannel.App), (stored, JoinChannel.Web)]);

        // The session of somebody else is unknown, and so is one without a device row its platform.
        await using var scope = factory.Services.CreateAsyncScope();
        var signals = scope.ServiceProvider.GetRequiredService<IDeviceSignals>();
        (await signals.GetSessionDeviceAsync(stranger.Id, phone.SessionId, Ct)).ShouldBe(new SessionDevice(null, null));
        await factory.ExecuteAsync($"DELETE FROM identity.customer_devices WHERE customer_id = '{phone.Id}'");
        (await signals.GetSessionDeviceAsync(phone.Id, phone.SessionId, Ct)).ShouldBe(new SessionDevice(stored, null));
    }

    /// <summary>AC 12: from the orders, never from <c>customers.first_delivered_order_at</c>, which the outbox sets later.</summary>
    [Fact]
    public async Task NewCustomer_IsDecidedByTheOrders()
    {
        var admin = await factory.SuperAdminClientAsync();
        var (campaign, variant) = (await admin.CampaignInAsync("Active"), await admin.NewVariantAsync());
        var buyers = new List<Buyer> { await factory.NewBuyerAsync(), await factory.NewBuyerAsync(), await factory.NewBuyerAsync(), await factory.NewBuyerAsync() };
        var orders = new List<Guid>();
        foreach (var buyer in buyers.Take(3))
        {
            orders.Add(await buyer.CheckoutIdAsync(variant));
        }

        await admin.AdvanceAsync(orders[0], "Confirmed", "Preparing", "OutForDelivery", "Delivered");
        await admin.AdvanceAsync(orders[1], "Confirmed", "Preparing", "OutForDelivery", "Delivered");
        (await admin.AdminReturnAsync(orders[1])).EnsureSuccessStatusCode();
        await admin.AdvanceAsync(orders[2], "Confirmed");
        (await factory.QueryAsync($"SELECT first_delivered_order_at IS NULL FROM identity.customers WHERE id = '{buyers[0].CustomerId}'", r => r.GetBoolean(0))).Single().ShouldBeTrue();
        var group = await factory.OpenGroupAsync(new GroupPerson(buyers[0].Session), campaign);
        foreach (var buyer in buyers.Skip(1))
        {
            (await factory.JoinGroupAsync(new GroupPerson(buyer.Session), group)).Code().ShouldBe("ok");
        }

        (await factory.LoadGroupAsync(group.Id)).Members.Select(m => m.IsNewCustomerAtJoin).ShouldBe([false, false, true, true]);

        await using var scope = factory.Services.CreateAsyncScope();
        var history = scope.ServiceProvider.GetRequiredService<ICustomerOrderHistory>();
        (await history.GetCustomersWithDeliveredOrderAsync(buyers.Select(b => b.CustomerId).ToList(), Ct)).ShouldBe([buyers[0].CustomerId, buyers[1].CustomerId], ignoreOrder: true);
        (await history.GetCustomersWithDeliveredOrderAsync([], Ct)).ShouldBeEmpty();
    }

    [Fact]
    public async Task Locks_NeedATransaction()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;

        await Should.ThrowAsync<InvalidOperationException>(() => services.GetRequiredService<ICustomerLock>().LockAsync(Guid.CreateVersion7(), Ct));
        await Should.ThrowAsync<InvalidOperationException>(() => services.GetRequiredService<IGroupOrderRepository>().GetForUpdateAsync(Guid.CreateVersion7(), Ct));
        await Should.ThrowAsync<InvalidOperationException>(() => services.GetRequiredService<ICartTransfer>().TakeAllAsync(Guid.CreateVersion7(), Ct));
    }

    private async Task<Zebda.Domain.Gamification.Campaigns.CampaignRules> LoadCampaignRulesAsync(Guid id)
    {
        await using var db = factory.CreateDbContext();
        return (await db.Campaigns.AsNoTracking().SingleAsync(c => c.Id == id, Ct)).Rules;
    }

    private sealed class FixedCode(string code) : IInviteCodeGenerator
    {
        public string Generate() => code;
    }
}

internal static class CartAssertions
{
    public static void ShouldBeSubsetOfAll<T>(this IEnumerable<T> all, IEnumerable<T> part) => part.Except(all).ShouldBeEmpty();
}
