using Zebda.Domain.Common;
using Zebda.Domain.Gamification;
using Zebda.Domain.Gamification.Campaigns;
using Zebda.Domain.Gamification.Groups;
using static Zebda.Domain.Tests.Gamification.CampaignTestData;

namespace Zebda.Domain.Tests.Gamification;

/// <summary>P5 B3a: transitions and limits of the group aggregate.</summary>
public class GroupOrderTests
{
    private static readonly Guid Organiser = Guid.CreateVersion7();
    private static readonly Guid Sara = Guid.CreateVersion7();
    private static readonly Guid Omar = Guid.CreateVersion7();
    private static readonly Guid Rice = Guid.CreateVersion7();
    private static readonly Guid Oil = Guid.CreateVersion7();
    private static readonly JoinFacts Facts = new(JoinChannel.App, IsNewCustomer: true, "aa11", "203.0.113.7");

    private static GroupOrder NewGroup(CampaignRules? rules = null, DateTimeOffset? endsAt = null, params GroupItem[] items) =>
        GroupOrder.Create(In(CampaignStatus.Active, Values(endsAt: endsAt, rules: rules)), Organiser, Facts, "7K3M9QXZ", items, Now);

    private static Guid Join(GroupOrder group, Guid customer, DateTimeOffset? at = null)
    {
        group.Join(customer, Facts, at ?? Now.AddMinutes(1)).IsSuccess.ShouldBeTrue();
        return group.ActiveMember(customer)!.Id;
    }

    private static Guid? GroupIdOf(Error error) => error.Extensions?[GroupErrors.GroupOrderIdExtension] as Guid?;

    [Fact]
    public void Create_StoresTheRulesTheOrganiserAndTheLines()
    {
        var campaign = In(CampaignStatus.Active);

        var group = GroupOrder.Create(campaign, Organiser, new(JoinChannel.Web, false, null, null), "7K3M9QXZ", [new(Rice, 2, Now.AddDays(-2)), new(Oil, 5, Now.AddDays(-3))], Now);

        group.CampaignId.ShouldBe(campaign.Id);
        group.RulesSnapshot.ShouldBe(campaign.Rules);
        group.OrganiserId.ShouldBe(Organiser);
        group.InviteCode.ShouldBe("7K3M9QXZ");
        group.Status.ShouldBe(GroupOrderStatus.Open);
        (group.CreatedAt, group.UpdatedAt, group.ExpiresAt).ShouldBe((Now, Now, Now.AddMinutes(120)));
        (group.TemplateItems, group.ClosedAt, group.ItemsChangedAt, group.OrderId, group.FlaggedSuspicious).ShouldBe((null, null, null, null, false));
        var member = group.Members.ShouldHaveSingleItem();
        (member.GroupOrderId, member.CustomerId, member.Role, member.Status, member.JoinedAt, member.LeftAt).ShouldBe((group.Id, Organiser, GroupMemberRole.Organiser, GroupMemberStatus.Active, Now, null));
        (member.JoinedVia, member.IsNewCustomerAtJoin, member.JoinDeviceHash, member.JoinIp).ShouldBe((JoinChannel.Web, false, null, null));
        group.Items.Select(i => (i.GroupOrderId, i.MemberId, i.VariantId, i.Quantity, i.AddedAt, i.UpdatedAt)).ShouldBe(
            [(group.Id, member.Id, Oil, 5, Now.AddDays(-3), Now), (group.Id, member.Id, Rice, 2, Now.AddDays(-2), Now)]);
        group.ActiveMemberCount.ShouldBe(0);
    }

    [Theory]
    [InlineData(119, 119)]
    [InlineData(120, 120)]
    [InlineData(121, 120)]
    public void Create_EndsWithTheWindow_OrWithTheCampaign(int campaignMinutes, int expectedMinutes) =>
        NewGroup(endsAt: Now.AddMinutes(campaignMinutes)).ExpiresAt.ShouldBe(Now.AddMinutes(expectedMinutes));

    [Fact]
    public void Template_IsFrozen_OnlyForTheCopyRule()
    {
        var rules = Example().Participation(p => p with { Rule = ParticipationRule.CopyOrganiserCart });
        var group = NewGroup(rules, null, new GroupItem(Rice, 2, Now), new GroupItem(Oil, 1, Now));
        var organiser = group.ActiveMember(Organiser)!.Id;

        group.SetItem(organiser, Rice, 9, Now).IsSuccess.ShouldBeTrue();
        group.RemoveItem(organiser, Oil, Now).ShouldBeTrue();

        group.TemplateItems.ShouldBe([new TemplateItem(Rice, 2), new TemplateItem(Oil, 1)]);
    }

    [Fact]
    public void StatusAt_IsExpired_FromExactlyTheEnd()
    {
        var group = NewGroup();

        group.StatusAt(group.ExpiresAt - Microsecond).ShouldBe(GroupOrderStatus.Open);
        group.CheckOpen(group.ExpiresAt - Microsecond).IsSuccess.ShouldBeTrue();
        group.StatusAt(group.ExpiresAt).ShouldBe(GroupOrderStatus.Expired);
        group.CheckOpen(group.ExpiresAt).Error.ShouldBe(GroupErrors.Expired);
        group.Status.ShouldBe(GroupOrderStatus.Open);

        group.Close(GroupOrderStatus.Cancelled, Now);
        group.StatusAt(group.ExpiresAt).ShouldBe(GroupOrderStatus.Cancelled);
        group.CheckOpen(Now).Error.ShouldBe(GroupErrors.Closed);
    }

    [Fact]
    public void Join_AddsAMember_UntilTheSnapshotIsFull()
    {
        var group = NewGroup(Example().Group(g => g with { MaxMembers = 2 }));

        Join(group, Sara);
        group.Join(Omar, new(JoinChannel.Web, false, null, null), Now.AddMinutes(2)).IsSuccess.ShouldBeTrue();

        group.ActiveMemberCount.ShouldBe(2);
        group.Members.Select(m => m.CustomerId).ShouldBe([Organiser, Sara, Omar]);
        var omar = group.ActiveMember(Omar)!;
        (omar.Role, omar.JoinedVia, omar.IsNewCustomerAtJoin, omar.JoinedAt).ShouldBe((GroupMemberRole.Member, JoinChannel.Web, false, Now.AddMinutes(2)));
        group.UpdatedAt.ShouldBe(Now.AddMinutes(2));
        group.Join(Guid.CreateVersion7(), Facts, Now).Error.ShouldBe(GroupErrors.Full);
    }

    [Fact]
    public void Join_RefusesWhoIsAlreadyThere_WithTheGroupId()
    {
        var group = NewGroup();
        Join(group, Sara);

        foreach (var at in new[] { Now.AddMinutes(1), group.ExpiresAt })
        {
            var organiser = group.Join(Organiser, Facts, at).Error;
            var member = group.Join(Sara, Facts, at).Error;

            (organiser.Code, GroupIdOf(organiser)).ShouldBe(("group.organiser_cannot_join", group.Id));
            (member.Code, GroupIdOf(member)).ShouldBe(("group.already_member", group.Id));
        }
    }

    [Fact]
    public void Rejoin_UsesTheSameRow_AsTheLastToJoin_WithoutItems()
    {
        var group = NewGroup(Example().Group(g => g with { MaxMembers = 2 }));
        var sara = Join(group, Sara);
        Join(group, Omar, Now.AddMinutes(2));
        group.SetItem(sara, Rice, 2, Now.AddMinutes(3)).IsSuccess.ShouldBeTrue();

        group.Leave(sara, Now.AddMinutes(4));

        var member = group.FindMember(sara)!;
        (member.Status, member.LeftAt, group.Items.Count, group.ActiveMember(Sara)).ShouldBe((GroupMemberStatus.Left, Now.AddMinutes(4), 0, null));

        group.Join(Sara, new(JoinChannel.Web, false, "bb22", null), Now.AddMinutes(5)).IsSuccess.ShouldBeTrue();

        group.Members.Count.ShouldBe(3);
        group.Members[^1].Id.ShouldBe(sara);
        (member.Status, member.LeftAt, member.JoinedAt).ShouldBe((GroupMemberStatus.Active, null, Now.AddMinutes(5)));
        (member.JoinedVia, member.IsNewCustomerAtJoin, member.JoinDeviceHash, member.JoinIp).ShouldBe((JoinChannel.Web, false, "bb22", null));
        group.Items.ShouldBeEmpty();
        group.Join(Guid.CreateVersion7(), Facts, Now.AddMinutes(6)).Error.ShouldBe(GroupErrors.Full);
    }

    [Fact]
    public void Rejoin_NeedsAFreePlace()
    {
        var group = NewGroup(Example().Group(g => g with { MaxMembers = 1 }));
        group.Leave(Join(group, Sara), Now.AddMinutes(2));
        Join(group, Omar, Now.AddMinutes(3));

        group.Join(Sara, Facts, Now.AddMinutes(4)).Error.ShouldBe(GroupErrors.Full);
        group.FindMember(group.Members.Single(m => m.CustomerId == Sara).Id)!.Status.ShouldBe(GroupMemberStatus.Left);
    }

    [Fact]
    public void Removed_CannotComeBack_AlsoWhenOthersLeft()
    {
        var group = NewGroup();
        var (sara, omar) = (Join(group, Sara), Join(group, Omar));
        group.SetItem(sara, Rice, 2, Now.AddMinutes(2)).IsSuccess.ShouldBeTrue();

        group.Remove(sara, Now.AddMinutes(3));
        group.Leave(omar, Now.AddMinutes(4));

        (group.FindMember(sara)!.Status, group.FindMember(sara)!.LeftAt, group.Items.Count).ShouldBe((GroupMemberStatus.Removed, Now.AddMinutes(3), 0));
        group.Join(Sara, Facts, Now.AddMinutes(5)).Error.ShouldBe(GroupErrors.MemberRemoved);
        group.Join(Sara, Facts, group.ExpiresAt).Error.ShouldBe(GroupErrors.MemberRemoved);
    }

    [Fact]
    public void Items_BelongToOnePerson_AndOnlyMembersChangesAreNews()
    {
        var group = NewGroup(null, null, new GroupItem(Rice, 1, Now));
        var (organiser, sara) = (group.ActiveMember(Organiser)!.Id, Join(group, Sara));

        group.SetItem(organiser, Rice, 2, Now.AddMinutes(2)).IsSuccess.ShouldBeTrue();
        group.ItemsChangedAt.ShouldBeNull();
        group.SetItem(sara, Rice, 5, Now.AddMinutes(3)).IsSuccess.ShouldBeTrue();
        group.ItemsChangedAt.ShouldBe(Now.AddMinutes(3));
        group.SetItem(sara, Rice, 5, Now.AddMinutes(4)).IsSuccess.ShouldBeTrue();
        (group.ItemsChangedAt, group.UpdatedAt).ShouldBe((Now.AddMinutes(3), Now.AddMinutes(3)));
        (group.FindItem(organiser, Rice)!.Quantity, group.FindItem(sara, Rice)!.Quantity).ShouldBe((2, 5));

        group.RemoveItem(sara, Oil, Now.AddMinutes(5)).ShouldBeFalse();
        group.UpdatedAt.ShouldBe(Now.AddMinutes(3));
        group.SetItem(sara, Oil, 1, Now.AddMinutes(6)).IsSuccess.ShouldBeTrue();
        group.RemoveItem(sara, Oil, Now.AddMinutes(7), byOrganiser: true).ShouldBeTrue();
        (group.ItemsChangedAt, group.UpdatedAt).ShouldBe((Now.AddMinutes(6), Now.AddMinutes(7)));
        group.RemoveItem(sara, Rice, Now.AddMinutes(8)).ShouldBeTrue();
        group.ItemsChangedAt.ShouldBe(Now.AddMinutes(8));
    }

    [Fact]
    public void ChangedQuantity_KeepsAddedAt()
    {
        var group = NewGroup(null, null, new GroupItem(Rice, 1, Now.AddDays(-1)));

        group.SetItem(group.ActiveMember(Organiser)!.Id, Rice, 3, Now.AddMinutes(1)).IsSuccess.ShouldBeTrue();

        (group.Items[0].AddedAt, group.Items[0].UpdatedAt).ShouldBe((Now.AddDays(-1), Now.AddMinutes(1)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(1000)]
    public void Quantity_Is1To999(int quantity)
    {
        var group = NewGroup();

        group.SetItem(group.ActiveMember(Organiser)!.Id, Rice, quantity, Now).Error.ShouldBe(GroupErrors.QuantityOutOfRange);
        group.SetItem(group.ActiveMember(Organiser)!.Id, Rice, 999, Now).IsSuccess.ShouldBeTrue();
        group.SetItem(group.ActiveMember(Organiser)!.Id, Rice, 1, Now).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void LineLimit_IsPerPerson_AndDoesNotApplyToTheMovedCart()
    {
        var moved = Enumerable.Range(0, 51).Select(_ => new GroupItem(Guid.CreateVersion7(), 1, Now)).ToArray();
        var group = NewGroup(null, null, moved);
        var (organiser, sara) = (group.ActiveMember(Organiser)!.Id, Join(group, Sara));

        group.Items.Count.ShouldBe(51);
        group.SetItem(organiser, Rice, 1, Now).Error.ShouldBe(GroupErrors.LineLimitReached);
        group.SetItem(organiser, moved[50].VariantId, 2, Now).IsSuccess.ShouldBeTrue();
        for (var i = 0; i < 50; i++)
        {
            group.SetItem(sara, moved[i].VariantId, 1, Now).IsSuccess.ShouldBeTrue();
        }

        group.SetItem(sara, moved[50].VariantId, 1, Now).Error.ShouldBe(GroupErrors.LineLimitReached);
        group.SetItem(sara, moved[0].VariantId, 2, Now).IsSuccess.ShouldBeTrue();
    }

    [Theory]
    [InlineData(GroupOrderStatus.Expired)]
    [InlineData(GroupOrderStatus.Cancelled)]
    public void Close_ReturnsTheOrganisersItems_AndDeletesAll(GroupOrderStatus status)
    {
        var group = NewGroup(null, null, new GroupItem(Rice, 2, Now.AddDays(-1)), new GroupItem(Oil, 1, Now.AddDays(-2)));
        group.SetItem(Join(group, Sara), Rice, 7, Now.AddMinutes(2)).IsSuccess.ShouldBeTrue();

        group.Close(status, Now.AddMinutes(3)).ShouldBe([new(Oil, 1, Now.AddDays(-2)), new(Rice, 2, Now.AddDays(-1))]);

        (group.Status, group.ClosedAt, group.UpdatedAt, group.Items.Count, group.ActiveMemberCount).ShouldBe((status, Now.AddMinutes(3), Now.AddMinutes(3), 0, 1));
        Should.Throw<InvalidOperationException>(() => group.Close(status, Now));
    }

    [Theory]
    [InlineData(GroupOrderStatus.Open)]
    [InlineData(GroupOrderStatus.CheckedOut)]
    public void Close_IsNotForOtherStatuses(GroupOrderStatus status) =>
        Should.Throw<ArgumentOutOfRangeException>(() => NewGroup().Close(status, Now));

    /// <summary>The handlers answer the customer first; reaching the aggregate anyway is a mistake in the code.</summary>
    [Fact]
    public void ChangesThatTheCallerMustRefuse_Throw()
    {
        var group = NewGroup(null, null, new GroupItem(Rice, 1, Now));
        var (organiser, sara) = (group.ActiveMember(Organiser)!.Id, Join(group, Sara));

        Should.Throw<InvalidOperationException>(() => group.Leave(organiser, Now));
        Should.Throw<InvalidOperationException>(() => group.Remove(organiser, Now));
        Should.Throw<InvalidOperationException>(() => group.Leave(Guid.CreateVersion7(), Now));
        Should.Throw<InvalidOperationException>(() => group.SetItem(sara, Rice, 1, group.ExpiresAt));
        Should.Throw<InvalidOperationException>(() => group.RemoveItem(organiser, Rice, group.ExpiresAt));
        Should.Throw<InvalidOperationException>(() => group.Leave(sara, group.ExpiresAt));
        group.Leave(sara, Now);
        Should.Throw<InvalidOperationException>(() => group.SetItem(sara, Rice, 1, Now));
    }

    [Theory]
    [InlineData(RewardKind.InstantPercent, CampaignRewardStatus.Applied)]
    [InlineData(RewardKind.InstantFixed, CampaignRewardStatus.Applied)]
    [InlineData(RewardKind.Credit, CampaignRewardStatus.Pending)]
    public void CampaignReward_StartsByItsKind(RewardKind kind, CampaignRewardStatus expected)
    {
        var (campaign, group, order) = (Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7());

        var reward = CampaignReward.Create(campaign, group, order, Sara, BeneficiaryRole.Invitee, kind, 2_000, 0, Now);

        (reward.CampaignId, reward.GroupOrderId, reward.OrderId, reward.BeneficiaryCustomerId, reward.BeneficiaryRole, reward.RewardKind).ShouldBe((campaign, group, order, Sara, BeneficiaryRole.Invitee, kind));
        (reward.Amount, reward.TierReached, reward.Status, reward.CreatedAt, reward.UpdatedAt).ShouldBe((2_000, 0, expected, Now, Now));
        Should.Throw<ArgumentOutOfRangeException>(() => CampaignReward.Create(campaign, group, order, Sara, BeneficiaryRole.Invitee, kind, 0, 0, Now));
        Should.Throw<ArgumentOutOfRangeException>(() => CampaignReward.Create(campaign, group, order, Sara, BeneficiaryRole.Invitee, kind, 1, -1, Now));
    }
}
