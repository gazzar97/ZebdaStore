using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Application.Gamification;
using Zebda.Application.Gamification.Groups;
using Zebda.Domain.Gamification.Groups;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Api.IntegrationTests.Gamification;

/// <summary>P5 B3b AC 2–5 and 8: what the Gamification tables say about a group. Earlier groups and rewards are written directly.</summary>
[Collection(ApiCollection.Name)]
public class GroupDataReaderTests(ZebdaApiFactory factory)
{
    private const string Ip = "203.0.113.5";

    private static readonly DateTimeOffset Now = new(2027, 3, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly Guid _a = Guid.CreateVersion7();
    private readonly Guid _b = Guid.CreateVersion7();
    private readonly Guid _c = Guid.CreateVersion7();
    private readonly Guid _d = Guid.CreateVersion7();
    private readonly Guid _e = Guid.CreateVersion7();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>Seven days, so that a fixed number of 30 would be noticed.</summary>
    private async Task<Guid> CampaignAsync() =>
        await (await factory.SuperAdminClientAsync()).CampaignInAsync("Active", CampaignTestHelpers.Body().With("rules.eligibility.periodDays", 7));

    private async Task<GroupData> LoadAsync(Guid group) => (await factory.Services.LoadGroupDataAsync(group, Now)).ShouldNotBeNull();

    private static SeedMember Qualified(Guid customer) => new(customer, "Qualified");

    private static SeedMember NotQualified(Guid customer) => new(customer, "NotQualified");

    [Fact]
    public async Task PeopleAndItems_AreInTheOrderOfTheLines()
    {
        var campaign = await CampaignAsync();
        var end = Guid.NewGuid().ToString()[8..];
        var (first, second) = (Guid.Parse("00000000" + end), Guid.Parse("10000000" + end));
        var group = await factory.SeedGroupAsync(campaign, _a, null,
        [
            new(_b, JoinedAt: Now.AddMinutes(5), Device: "beef"),
            new(_c, JoinedAt: Now.AddMinutes(-60), Id: second),
            new(_d, JoinedAt: Now.AddMinutes(-60), Id: first),
            new(_e, Status: "Left"),
            new(Guid.CreateVersion7(), Status: "Removed"),
        ]);
        await factory.ExecuteAsync($"UPDATE gamification.group_order_members SET joined_at = '{Now.AddMinutes(10):O}' WHERE group_order_id = '{group}' AND role = 'Organiser'");
        var variants = Enumerable.Range(0, 4).Select(_ => Guid.CreateVersion7()).Order().ToArray();
        await factory.SeedItemsAsync(group, _a, (variants[3], 4), (variants[0], 1), (variants[2], 3), (variants[1], 2));
        await factory.SeedItemsAsync(group, _d, (variants[0], 9));
        await factory.SeedItemsAsync(group, _e, (variants[0], 7));
        await factory.ExecuteAsync($"UPDATE gamification.group_order_items SET added_at = '{Now:O}' WHERE group_order_id = '{group}' AND variant_id IN ('{variants[1]}', '{variants[2]}')");
        await factory.ExecuteAsync($"UPDATE gamification.campaigns SET rules = jsonb_set(rules, '{{organiserReward,maxAmount}}', '1') WHERE id = '{campaign}'");

        var data = await LoadAsync(group);

        (data.GroupOrderId, data.CampaignId, data.Rules.OrganiserReward.MaxAmount, data.Template.Count).ShouldBe((group, campaign, 15_000, 0)); // the snapshot
        data.People.Select(p => (p.CustomerId, p.Role, p.DeviceHash)).ShouldBe( // the organiser is first, although the last by time
            [(_a, GroupMemberRole.Organiser, null), (_d, GroupMemberRole.Member, null), (_c, GroupMemberRole.Member, null), (_b, GroupMemberRole.Member, "beef")]);
        (data.People[1].MemberId, data.People[1].JoinedAt, data.People[3].JoinedAt).ShouldBe((first, Now.AddMinutes(-60), Now.AddMinutes(5)));
        data.People[0].Items.Select(i => (i.VariantId, i.Quantity)).ShouldBe([(variants[3], 4), (variants[0], 1), (variants[1], 2), (variants[2], 3)]);
        data.People.Skip(1).Select(p => p.Items.Sum(i => i.Quantity)).ShouldBe([9, 0, 0]);
    }

    [Fact]
    public async Task TheTemplate_IsTheStoredOne_AndAnUnknownGroupIsNull()
    {
        var group = await factory.SeedGroupAsync(await CampaignAsync(), _a, null, []);
        var variant = Guid.CreateVersion7();
        await factory.ExecuteAsync($"UPDATE gamification.group_orders SET template_items = '[{{\"variantId\": \"{variant}\", \"quantity\": 3}}]' WHERE id = '{group}'");

        (await LoadAsync(group)).Template.ShouldBe([new TemplateItem(variant, 3)]);
        (await factory.Services.LoadGroupDataAsync(Guid.CreateVersion7(), Now)).ShouldBeNull();
    }

    /// <summary>B3b verdict 6: the view of a group that was ordered needs its people too, so the status is not asked here.</summary>
    [Fact]
    public async Task ACheckedOutGroup_IsLoadedLikeAnOpenOne()
    {
        var group = await factory.SeedGroupAsync(await CampaignAsync(), _a, Now.AddDays(-1), [new(_b)]);

        (await LoadAsync(group)).People.Select(p => p.CustomerId).ShouldBe([_a, _b]);
    }

    /// <summary>AC 2: one living reward of anybody is enough. The same groups count for the organiser and for the pair.</summary>
    [Theory]
    [InlineData(1, "Applied")]
    [InlineData(1, "Pending")]
    [InlineData(1, "Granted")]
    [InlineData(1, "Reversed", "Reversed", "Granted")]
    [InlineData(1, "Void", "Pending")]
    [InlineData(1, "Applied", "Pending", "Pending")] // one group, not three
    [InlineData(0, "Void")]
    [InlineData(0, "Reversed")]
    [InlineData(0, "Void", "Reversed", "Void")]
    [InlineData(0)]
    public async Task ARewardedGroup_HasALivingReward(int expected, params string[] rewards)
    {
        var campaign = await CampaignAsync();
        await factory.SeedGroupAsync(campaign, _a, Now.AddDays(-1), [Qualified(_b)], rewards);
        var group = await factory.SeedGroupAsync(campaign, _a, null, [new(_b)]);

        var history = (await LoadAsync(group)).History;

        (history.RewardedGroupsInPeriod, history.TimesRewardedWithOrganiser.GetValueOrDefault(_b)).ShouldBe((expected, expected));
    }

    /// <summary>AC 3: exactly seven days ago is over, one microsecond later is not.</summary>
    [Fact]
    public async Task ThePeriod_IsExact_AndForThisOrganiserAndCampaign()
    {
        var (campaign, otherCampaign) = (await CampaignAsync(), await CampaignAsync());
        var group = await factory.SeedGroupAsync(campaign, _a, null, [new(_b)]);
        async Task<int> CountAsync() => (await LoadAsync(group)).History.RewardedGroupsInPeriod;

        await factory.SeedGroupAsync(campaign, _a, Now.AddDays(-7), [Qualified(_c)], "Applied");
        await factory.SeedGroupAsync(campaign, _c, Now.AddDays(-1), [Qualified(_a)], "Applied");
        await factory.SeedGroupAsync(otherCampaign, _a, Now.AddDays(-1), [Qualified(_c)], "Applied");
        (await CountAsync()).ShouldBe(0);

        await factory.SeedGroupAsync(campaign, _a, Now.AddDays(-7).AddMicroseconds(1), [Qualified(_c)], "Applied");
        (await CountAsync()).ShouldBe(1);
        await factory.SeedGroupAsync(campaign, _a, Now, [Qualified(_c)], "Pending");
        (await CountAsync()).ShouldBe(2);
    }

    /// <summary>AC 4: B has one group of A and one of their own with A; the others are not a pair with B, or not of this campaign.</summary>
    [Fact]
    public async Task APair_CountsInBothDirections_WhereTheFriendQualified()
    {
        var (campaign, otherCampaign) = (await CampaignAsync(), await CampaignAsync());
        await factory.SeedGroupAsync(campaign, _a, Now.AddDays(-900), [Qualified(_b)], "Applied"); // no time limit
        await factory.SeedGroupAsync(campaign, _b, Now.AddDays(-2), [Qualified(_a), Qualified(_c)], "Granted");
        await factory.SeedGroupAsync(campaign, _a, Now.AddDays(-3), [NotQualified(_b), Qualified(_d)], "Applied");
        await factory.SeedGroupAsync(campaign, _b, Now.AddDays(-4), [NotQualified(_a)], "Applied");
        await factory.SeedGroupAsync(campaign, _e, Now.AddDays(-5), [Qualified(_a), Qualified(_b)], "Applied"); // both only members
        await factory.SeedGroupAsync(otherCampaign, _a, Now.AddDays(-6), [Qualified(_b)], "Applied");
        await factory.SeedGroupAsync(campaign, _a, Now.AddDays(-7), [Qualified(_b)], "Void");
        var group = await factory.SeedGroupAsync(campaign, _a, null, [new(_b), new(_c), new(_d)]);

        var times = (await LoadAsync(group)).History.TimesRewardedWithOrganiser;

        times.OrderBy(t => t.Value).ShouldBe([KeyValuePair.Create(_d, 1), KeyValuePair.Create(_b, 2)]); // C was with B, never with A
    }

    /// <summary>D-067: no time limit, also when the friend was the organiser.</summary>
    [Fact]
    public async Task APair_WithSwappedRoles_CountsForever()
    {
        var campaign = await CampaignAsync();
        await factory.SeedGroupAsync(campaign, _b, Now.AddDays(-900), [Qualified(_a)], "Applied");
        var group = await factory.SeedGroupAsync(campaign, _a, null, [new(_b)]);

        (await LoadAsync(group)).History.TimesRewardedWithOrganiser.ShouldBe([KeyValuePair.Create(_b, 1)]);
    }

    /// <summary>AC 5: any campaign, also when the order was cancelled or nobody was rewarded.</summary>
    [Fact]
    public async Task CountedBefore_NeedsACheckedOutGroup_NotAReward()
    {
        var (campaign, otherCampaign) = (await CampaignAsync(), await CampaignAsync());
        var stranger = Guid.CreateVersion7();
        await factory.SeedGroupAsync(otherCampaign, _e, Now.AddDays(-400), [Qualified(_b), Qualified(stranger)], "Void");
        await factory.SeedGroupAsync(campaign, _e, Now.AddDays(-1), [Qualified(_c), NotQualified(_d)]);
        await factory.SeedGroupAsync(otherCampaign, _d, null, [Qualified(_e)]); // still open
        var group = await factory.SeedGroupAsync(campaign, _a, null, [new(_b), new(_c), new(_d), new(_e)]);

        (await LoadAsync(group)).History.CountedBefore.ShouldBe([_b, _c], ignoreOrder: true);
    }

    /// <summary>
    /// AC 8. The first join is outside or inside the ten minutes that end with the last one; the four between them, of people who left,
    /// in a closed group and in another campaign, are inside.
    /// </summary>
    [Theory]
    [InlineData(0, 5)]
    [InlineData(1, 6)]
    public async Task WebJoins_AreCountedInTheTenMinutesBeforeAJoin(int microseconds, int expected)
    {
        var (campaign, otherCampaign) = (await CampaignAsync(), await CampaignAsync());
        SeedMember Web(int minutesAgo, string status = "Active", string? ip = Ip) =>
            new(Guid.CreateVersion7(), Status: status, Via: "Web", Ip: ip, JoinedAt: Now.AddMinutes(-minutesAgo));
        await factory.SeedGroupAsync(otherCampaign, _a, Now, [Web(1), Web(2, status: "Left")]);
        await factory.SeedGroupAsync(campaign, _e, Now, [Web(1), Web(1), Web(1)]); // another organiser
        var group = await factory.SeedGroupAsync(campaign, _a, null,
        [
            Web(0),
            Web(3, status: "Left"),
            Web(4, status: "Removed"),
            Web(0) with { JoinedAt = Now.AddMinutes(-10).AddMicroseconds(microseconds) },
            new(_b, Ip: Ip, JoinedAt: Now.AddMinutes(-1)), // App
            Web(1, ip: "203.0.113.6"),
            Web(-1, status: "Left"), // later than every active member
            .. Enumerable.Range(0, 7).Select(_ => Web(1, ip: null)), // unknown addresses are not one address
        ]);

        (await LoadAsync(group)).History.WebJoinsFromOneIp.ShouldBe(expected);
    }

    /// <summary>Only joins of people who are still here are looked at, and starting a group is not a join (08 §4.3).</summary>
    [Fact]
    public async Task WebJoins_OfPeopleWhoLeft_AndTheOrganiser_AreNotAskedFor()
    {
        SeedMember Web(int minutesAgo, string status) => new(Guid.CreateVersion7(), Status: status, Via: "Web", Ip: Ip, JoinedAt: Now.AddMinutes(-minutesAgo));
        var campaign = await CampaignAsync();
        var group = await factory.SeedGroupAsync(campaign, _a, null, [Web(0, "Left"), Web(1, "Left"), Web(2, "Left"), Web(5, "Active"), new(_b, Ip: Ip)]);
        await factory.ExecuteAsync(
            $"UPDATE gamification.group_order_members SET joined_via = 'Web', join_ip = '{Ip}', joined_at = '{Now.AddMinutes(-6):O}' WHERE group_order_id = '{group}' AND role = 'Organiser'");

        (await LoadAsync(group)).History.WebJoinsFromOneIp.ShouldBe(1);

        await factory.ExecuteAsync($"UPDATE gamification.group_order_members SET joined_via = 'App' WHERE group_order_id = '{group}' AND role = 'Member'");
        (await LoadAsync(group)).History.WebJoinsFromOneIp.ShouldBe(0);
    }

    /// <summary>One later join from another address does not hide the many before it.</summary>
    [Fact]
    public async Task WebJoins_AreFound_AlsoAfterALaterJoinFromElsewhere()
    {
        SeedMember Web(int minutesAgo, string ip) => new(Guid.CreateVersion7(), Via: "Web", Ip: ip, JoinedAt: Now.AddMinutes(-minutesAgo));
        var group = await factory.SeedGroupAsync(await CampaignAsync(), _a, null, [Web(30, Ip), Web(29, Ip), Web(28, Ip), Web(1, "203.0.113.6")]);

        (await LoadAsync(group)).History.WebJoinsFromOneIp.ShouldBe(3);
    }

    /// <summary>Facts 6 starts from the members of this group, so one busy group does not mark every later one.</summary>
    [Fact]
    public async Task WebJoins_OfAnEarlierGroup_DoNotMarkThisOne()
    {
        var campaign = await CampaignAsync();
        SeedMember Web(DateTimeOffset joinedAt) => new(Guid.CreateVersion7(), Via: "Web", Ip: Ip, JoinedAt: joinedAt);
        await factory.SeedGroupAsync(campaign, _a, Now.AddDays(-1), [.. Enumerable.Range(0, 6).Select(i => Web(Now.AddDays(-1).AddMinutes(-i)))]);
        var group = await factory.SeedGroupAsync(campaign, _a, null, [Web(Now)]);

        (await LoadAsync(group)).History.WebJoinsFromOneIp.ShouldBe(1);
    }

    /// <summary>The screen must not wait for a command, and checkout, which has the group tracked, must not get its own old state back.</summary>
    [Fact]
    public async Task Load_TakesNoLock_AndTracksNothing()
    {
        var group = await factory.SeedGroupAsync(await CampaignAsync(), _a, null, [new(_b)]);
        await using var connection = new NpgsqlConnection(factory.ConnectionString);
        await connection.OpenAsync(Ct);
        await using var transaction = await connection.BeginTransactionAsync(Ct);
        await using (var hold = new NpgsqlCommand(
            $"SELECT 1 FROM gamification.group_orders WHERE id = '{group}' FOR UPDATE; UPDATE gamification.group_order_members SET status = 'Left', left_at = now() WHERE group_order_id = '{group}' AND role = 'Member'",
            connection,
            transaction))
        {
            await hold.ExecuteNonQueryAsync(Ct);
        }

        await using var scope = factory.Services.CreateAsyncScope();
        var (reader, db) = (scope.ServiceProvider.GetRequiredService<IGroupDataReader>(), scope.ServiceProvider.GetRequiredService<ZebdaDbContext>());
        (await reader.LoadAsync(group, Now, Ct).WaitAsync(TimeSpan.FromSeconds(10), Ct))!.People.Count.ShouldBe(2);
        db.ChangeTracker.Entries().ShouldBeEmpty();

        await db.GroupOrders.Include(g => g.Members).SingleAsync(g => g.Id == group, Ct);
        await transaction.CommitAsync(Ct);
        (await reader.LoadAsync(group, Now, Ct))!.People.ShouldHaveSingleItem().CustomerId.ShouldBe(_a);
    }
}
