using NSubstitute;
using Zebda.Application.Gamification;
using Zebda.Application.Gamification.Groups;
using Zebda.Application.Identity.Contracts;
using Zebda.Domain.Common;
using Zebda.Domain.Gamification.Campaigns;
using Zebda.Domain.Gamification.Groups;

namespace Zebda.Application.Tests.Gamification;

/// <summary>P5 B3a: every code of the group commands, the order of the checks, an overdue own group, and the data of the events.</summary>
public sealed class GroupCommandTests
{
    private static readonly TimeSpan Microsecond = TimeSpan.FromMicroseconds(1);

    private readonly GroupTestWorld _world = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>Moves the clock to <paramref name="group"/>'s end, or to just before it.</summary>
    private void GoToEnd(GroupOrder group, TimeSpan before = default) => _world.Time.SetUtcNow(group.ExpiresAt - before);

    // ----- Create -----

    [Fact]
    public async Task Create_MovesTheCart_AndLocksInOrder()
    {
        var (rice, oil) = (_world.Product(), _world.Product(orderable: false));
        _world.FillCart(_world.Organiser, (rice, 3));
        _world.Time.Advance(TimeSpan.FromMinutes(1) + TimeSpan.FromTicks(7));
        _world.FillCart(_world.Organiser, (oil, 2));

        var result = await _world.CreateAsync(ip: "203.0.113.7");

        var group = _world.Rows.ShouldHaveSingleItem();
        result.Value.ShouldBe(group.Id);
        group.CreatedAt.ShouldBe(GroupTestWorld.Now.AddMinutes(1)); // cut to what PostgreSQL stores
        group.ExpiresAt.ShouldBe(GroupTestWorld.Now.AddMinutes(121));
        group.Items.Select(i => (i.VariantId, i.Quantity)).ShouldBe([(rice, 3), (oil, 2)]);
        group.Items[0].AddedAt.ShouldBe(GroupTestWorld.Now);
        group.TemplateItems.ShouldBeNull();
        group.Members[0].JoinIp.ShouldBe("203.0.113.7");
        _world.CartText(_world.Organiser).ShouldBeEmpty();
        _world.Steps.ShouldBe(["lock customer", "lock cart", "find code", "save", "commit"]);
        _world.EventTexts().ShouldBe(["GroupCreated of Organiser {\"lines\":2}"]);
        (_world.Events[0].CampaignId, _world.Events[0].GroupOrderId, _world.Events[0].CreatedAt).ShouldBe((group.CampaignId, group.Id, group.CreatedAt));
    }

    [Fact]
    public async Task Create_FreezesTheTemplate_ForTheCopyRule()
    {
        var campaign = _world.AddCampaign(GroupTestWorld.Rules(rule: ParticipationRule.CopyOrganiserCart));
        var rice = _world.Product();
        _world.FillCart(_world.Organiser, (rice, 3));

        (await _world.CreateAsync(campaign: campaign.Id)).IsSuccess.ShouldBeTrue();

        _world.Rows[0].TemplateItems.ShouldBe([new TemplateItem(rice, 3)]);
    }

    [Theory]
    [InlineData(CustomerAccountStatus.Blocked, "customer.blocked")]
    [InlineData(CustomerAccountStatus.PendingDeletion, "common.unauthorized")]
    [InlineData(CustomerAccountStatus.Deleted, "common.unauthorized")]
    [InlineData(null, "common.unauthorized")]
    public async Task CreateAndJoin_NeedAnActiveAccount_BeforeAnythingElse(CustomerAccountStatus? status, string code)
    {
        _world.SetAccount(_world.Sara, status);

        _world.ShouldBeRefused(await _world.CreateAsync(_world.Sara, campaign: Guid.CreateVersion7()), code);
        _world.ShouldBeRefused(await _world.Join.HandleAsync(new(_world.Sara, Guid.CreateVersion7(), null, "ZZZZZZZZ"), Ct), code);
    }

    [Fact]
    public async Task Create_CampaignNotLive_ComesBeforeAnOwnGroup()
    {
        await _world.OpenGroupAsync();
        _world.Campaign.Pause(GroupTestWorld.Now).IsSuccess.ShouldBeTrue();

        _world.ShouldBeRefused(await _world.CreateAsync(), "campaign.not_active");
        _world.ShouldBeRefused(await _world.CreateAsync(campaign: Guid.CreateVersion7()), "campaign.not_active");
        _world.ShouldBeRefused(await _world.CreateAsync(campaign: _world.AddCampaign(status: CampaignStatus.Draft).Id), "campaign.not_active");
    }

    /// <summary>The caller organises one group and, by a row that cannot normally exist, is a member of another.</summary>
    [Fact]
    public async Task Create_AlreadyOpen_ComesBeforeMemberOfOtherGroup()
    {
        var other = await _world.OpenGroupAsync(_world.Sara);
        var own = await _world.OpenGroupAsync();
        other.Join(_world.Organiser, new(JoinChannel.App, true, null, null), GroupTestWorld.Now).IsSuccess.ShouldBeTrue();

        _world.ShouldBeRefused(await _world.CreateAsync(), "group.already_open", own.Id);
    }

    [Fact]
    public async Task Create_MemberOfOtherGroup_ComesBeforeAnEmptyCart()
    {
        var group = await _world.OpenGroupAsync();
        await _world.JoinOkAsync(group, _world.Sara);

        _world.ShouldBeRefused(await _world.CreateAsync(_world.Sara), "group.member_of_other_group", group.Id);

        // After leaving only the empty cart is left, with and without a cart row.
        (await _world.Leave.HandleAsync(new(_world.Sara, group.Id), Ct)).IsSuccess.ShouldBeTrue();
        _world.Forget();
        _world.ShouldBeRefused(await _world.CreateAsync(_world.Sara), "checkout.cart_empty");
        _world.CartRows.ShouldNotContainKey(_world.Sara);
        _world.FillCart(_world.Sara);
        _world.ShouldBeRefused(await _world.CreateAsync(_world.Sara), "checkout.cart_empty");
    }

    [Fact]
    public async Task Create_InAnotherCampaign_IsIndependent()
    {
        await _world.OpenGroupAsync();
        _world.FillCart(_world.Organiser, (_world.Product(), 1));

        (await _world.CreateAsync(campaign: _world.AddCampaign().Id)).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task Create_ClosesAnOwnOverdueGroupFirst_AndTakesItsItems()
    {
        var old = await _world.OpenGroupAsync();
        var elsewhere = await _world.OpenGroupAsync(campaign: _world.AddCampaign());
        await _world.JoinOkAsync(old, _world.Sara);
        var (rice, oil) = (_world.Product(), old.Items[0].VariantId);
        await _world.SetOkAsync(old, _world.Organiser, rice, 998);
        await _world.SetOkAsync(old, _world.Sara, rice, 1);
        GoToEnd(old);
        _world.FillCart(_world.Organiser, (rice, 2));

        var result = await _world.CreateAsync();

        old.Status.ShouldBe(GroupOrderStatus.Expired);
        old.Items.ShouldBeEmpty();
        var group = _world.Rows.Single(g => g.Id == result.Value);
        GroupTestWorld.Text(group.Items.Select(i => (i.VariantId, i.Quantity))).ShouldBe(GroupTestWorld.Text([(oil, 1), (rice, 999)]));
        _world.CartText(_world.Organiser).ShouldBeEmpty();
        elsewhere.Status.ShouldBe(GroupOrderStatus.Open);
        elsewhere.Items.Count.ShouldBe(1);
        // The first save must come before the new group: the database allows one Open row.
        _world.Steps.ShouldBe(["lock customer", "lock group", "lock cart", "save", "lock cart", "find code", "save", "commit"]);
        _world.EventTexts().ShouldBe(["Expired of Organiser {\"members\":1}", "GroupCreated of Organiser {\"lines\":2}"]);
    }

    /// <summary>The job closed the group between the search and the lock.</summary>
    [Fact]
    public async Task Create_WhenTheOverdueGroupWasJustClosed_DoesNotCloseItAgain()
    {
        var old = await _world.OpenGroupAsync();
        GoToEnd(old);
        _world.FillCart(_world.Organiser, (_world.Product(), 1));
        var groups = Substitute.For<IGroupOrderRepository>();
        groups.GetOpenMembershipsAsync(default, default, default, Ct).ReturnsForAnyArgs([]);
        groups.FindOverdueOwnGroupAsync(default, default, default, Ct).ReturnsForAnyArgs(old.Id);
        groups.GetForUpdateAsync(old.Id, Arg.Any<CancellationToken>()).Returns(_ =>
        {
            old.Close(GroupOrderStatus.Expired, old.ExpiresAt);
            return old;
        });

        (await _world.CreateWith(groups).HandleAsync(new(_world.Organiser, Guid.CreateVersion7(), null, _world.Campaign.Id), Ct)).IsSuccess.ShouldBeTrue();

        _world.EventTexts().ShouldBe(["GroupCreated of Organiser {\"lines\":1}"]);
    }

    [Fact]
    public async Task Create_GeneratesARepeatedCodeAgain_AtMostFiveTimes()
    {
        var taken = (await _world.OpenGroupAsync()).InviteCode;
        _world.FillCart(_world.Sara, (_world.Product(), 1));
        _world.Codes.Generate().Returns(taken, taken, taken, taken, "FREE0000");

        (await _world.CreateAsync(_world.Sara)).IsSuccess.ShouldBeTrue();
        _world.Rows[^1].InviteCode.ShouldBe("FREE0000");

        _world.FillCart(_world.Omar, (_world.Product(), 1));
        _world.Codes.ClearReceivedCalls();
        _world.Codes.Generate().Returns(taken);
        await Should.ThrowAsync<InvalidOperationException>(() => _world.CreateAsync(_world.Omar));
        _world.Codes.Received(5).Generate();
    }

    [Fact]
    public void GeneratedCodes_AreInTheStoredForm_AndDiffer()
    {
        var codes = Enumerable.Range(0, 2_000).Select(_ => new InviteCodeGenerator().Generate()).ToList();

        codes.ShouldAllBe(c => InviteCode.Normalize(c) == c);
        codes.Distinct().Count().ShouldBe(2_000);
        codes.SelectMany(c => c).Distinct().Count().ShouldBe(32);
    }

    // ----- Join -----

    [Fact]
    public async Task Join_AcceptsATypedCode_AndLocksInOrder()
    {
        _world.Codes.Generate().Returns("10ABCDEF");
        var group = await _world.OpenGroupAsync();

        (await _world.Join.HandleAsync(new(_world.Sara, Guid.CreateVersion7(), " ", " ioabcdef "), Ct)).Value.ShouldBe(group.Id);

        group.ActiveMember(_world.Sara)!.JoinIp.ShouldBeNull();
        _world.Steps.ShouldBe(["lock customer", "find code", "lock group", "save", "commit"]);
        _world.EventTexts().ShouldBe(["MemberJoined of Sara {\"joinedVia\":\"App\",\"rejoined\":false}"]);
    }

    [Fact]
    public async Task Join_UnknownCode_IsNotFound_AndACodeThatCannotExistIsNotLookedUp()
    {
        _world.ShouldBeRefused(await _world.Join.HandleAsync(new(_world.Sara, Guid.CreateVersion7(), null, "7K3M9QXZ"), Ct), "group.not_found");
        _world.Steps.ShouldBe(["lock customer", "find code"]);
        _world.Forget();

        foreach (var code in new[] { "7K3M9QX", "7K3M9QXZ0", "سلامعليك", "7K3M9QX\0" })
        {
            _world.ShouldBeRefused(await _world.Join.HandleAsync(new(_world.Sara, Guid.CreateVersion7(), null, code), Ct), "group.not_found");
        }

        _world.Steps.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Join_WhoIsThere_ComesBeforeTheStateOfTheGroup(bool cancelled)
    {
        var group = await _world.OpenGroupAsync();
        await _world.JoinOkAsync(group, _world.Sara);
        var omar = await _world.JoinOkAsync(group, _world.Omar);
        group.Remove(omar.Id, GroupTestWorld.Now);
        End(group, cancelled);

        // The organiser is also an active member, so this is the pair of the first two checks as well.
        _world.ShouldBeRefused(await _world.JoinAsync(group, _world.Organiser), "group.organiser_cannot_join", group.Id);
        _world.ShouldBeRefused(await _world.JoinAsync(group, _world.Sara), "group.already_member", group.Id);
        _world.ShouldBeRefused(await _world.JoinAsync(group, _world.Omar), "group.member_removed");
    }

    [Theory]
    [InlineData(false, "group.expired")]
    [InlineData(true, "group.closed")]
    public async Task Join_TheState_ComesBeforeAnotherGroup(bool cancelled, string code)
    {
        var group = await _world.OpenGroupAsync();
        End(group, cancelled);
        await _world.OpenGroupAsync(_world.Sara);

        _world.ShouldBeRefused(await _world.JoinAsync(group, _world.Sara), code);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Join_AnotherGroup_ComesBeforeFull(bool asOrganiser)
    {
        var campaign = _world.AddCampaign(GroupTestWorld.Rules(maxMembers: 1));
        var full = await _world.OpenGroupAsync(campaign: campaign);
        await _world.JoinOkAsync(full, _world.Omar);
        var other = await _world.OpenGroupAsync(asOrganiser ? _world.Sara : Guid.CreateVersion7(), campaign);
        if (!asOrganiser)
        {
            await _world.JoinOkAsync(other, _world.Sara);
        }

        _world.ShouldBeRefused(await _world.JoinAsync(full, _world.Sara), "group.member_of_other_group", other.Id);
        _world.ShouldBeRefused(await _world.JoinAsync(full, Guid.CreateVersion7()), "group.full");
    }

    [Fact]
    public async Task Join_CountsOnlyOpenGroupsOfTheCampaign()
    {
        var overdue = await _world.OpenGroupAsync(_world.Sara);
        var otherCampaign = await _world.OpenGroupAsync(_world.Omar, _world.AddCampaign());
        await _world.JoinOkAsync(otherCampaign, _world.Sara);
        GoToEnd(overdue);

        await _world.JoinOkAsync(await _world.OpenGroupAsync(), _world.Sara);
    }

    [Theory]
    [InlineData(CampaignStatus.Paused)]
    [InlineData(CampaignStatus.Ended)]
    public async Task Join_WorksWhileTheCampaignIsStopped(CampaignStatus status)
    {
        var group = await _world.OpenGroupAsync();
        (status == CampaignStatus.Paused ? _world.Campaign.Pause(GroupTestWorld.Now) : _world.Campaign.End(GroupTestWorld.Now)).Value.ShouldBeTrue();

        (await _world.JoinAsync(group, _world.Sara)).IsSuccess.ShouldBeTrue();
    }

    [Theory]
    [InlineData(DevicePlatformKind.Android, "App")]
    [InlineData(DevicePlatformKind.Ios, "App")]
    [InlineData(DevicePlatformKind.Web, "Web")]
    [InlineData(null, "App")]
    public async Task JoinFacts_ComeFromTheSessionAndTheOrders(DevicePlatformKind? platform, string via)
    {
        var session = Guid.CreateVersion7();
        _world.Devices.GetSessionDeviceAsync(_world.Sara, session, Arg.Any<CancellationToken>()).Returns(new SessionDevice("aa11", platform));
        _world.Orders.GetCustomersWithDeliveredOrderAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(new HashSet<Guid> { _world.Sara });
        var group = await _world.OpenGroupAsync();

        (await _world.Join.HandleAsync(new(_world.Sara, session, "203.0.113.7", group.InviteCode), Ct)).IsSuccess.ShouldBeTrue();

        var member = group.ActiveMember(_world.Sara)!;
        (member.JoinedVia.ToString(), member.IsNewCustomerAtJoin, member.JoinDeviceHash, member.JoinIp).ShouldBe((via, false, "aa11", "203.0.113.7"));
        group.ActiveMember(_world.Organiser)!.IsNewCustomerAtJoin.ShouldBeTrue();
        _world.EventTexts().ShouldBe([$"MemberJoined of Sara {{\"joinedVia\":\"{via}\",\"rejoined\":false}}"]);
    }

    // ----- Commands on a group -----

    public static TheoryData<string> OrganiserCommands => ["RemoveMember", "RemoveMemberItem", "Cancel"];

    public static TheoryData<string> GroupCommands => ["SetItem", "RemoveItem", "Leave", "RemoveMember", "RemoveMemberItem", "Cancel"];

    private Task<Result> RunAsync(string command, GroupOrder group, Guid customer, Guid? groupId = null)
    {
        var id = groupId ?? group.Id;
        var member = group.Members.FirstOrDefault(m => m.CustomerId == _world.Sara)?.Id ?? Guid.CreateVersion7();
        var variant = group.Items.Count > 0 ? group.Items[0].VariantId : Guid.CreateVersion7();
        return command switch
        {
            "SetItem" => _world.SetItem.HandleAsync(new(customer, id, variant, 2), Ct),
            "RemoveItem" => _world.RemoveItem.HandleAsync(new(customer, id, variant), Ct),
            "Leave" => _world.Leave.HandleAsync(new(customer, id), Ct),
            "RemoveMember" => _world.RemoveMember.HandleAsync(new(customer, id, member), Ct),
            "RemoveMemberItem" => _world.RemoveMemberItem.HandleAsync(new(customer, id, member, variant), Ct),
            _ => _world.Cancel.HandleAsync(new(customer, id), Ct),
        };
    }

    private void End(GroupOrder group, bool cancelled)
    {
        if (cancelled)
        {
            group.Close(GroupOrderStatus.Cancelled, GroupTestWorld.Now);
        }
        else
        {
            GoToEnd(group);
        }
    }

    [Theory]
    [MemberData(nameof(GroupCommands))]
    public async Task WhoIsNotInTheGroup_GetsNotFound_BeforeAnyOtherCheck(string command)
    {
        var group = await _world.OpenGroupAsync();
        await _world.JoinOkAsync(group, _world.Sara);
        var omar = await _world.JoinOkAsync(group, _world.Omar);
        group.Leave(omar.Id, GroupTestWorld.Now);
        GoToEnd(group);

        _world.ShouldBeRefused(await RunAsync(command, group, Guid.CreateVersion7()), "group.not_found");
        _world.ShouldBeRefused(await RunAsync(command, group, _world.Omar), "group.not_found");
        _world.ShouldBeRefused(await RunAsync(command, group, _world.Organiser, groupId: Guid.CreateVersion7()), "group.not_found");
    }

    [Theory]
    [MemberData(nameof(OrganiserCommands))]
    public async Task NotOrganiser_ComesBeforeTheState(string command)
    {
        var group = await _world.OpenGroupAsync();
        await _world.JoinOkAsync(group, _world.Sara);
        _world.ShouldBeRefused(await RunAsync(command, group, _world.Sara), "group.not_organiser");

        GoToEnd(group);
        _world.ShouldBeRefused(await RunAsync(command, group, _world.Sara), "group.not_organiser");
    }

    public static TheoryData<string, bool> GroupCommandsAtTheEnd
    {
        get
        {
            var data = new TheoryData<string, bool>();
            foreach (var command in new[] { "SetItem", "RemoveItem", "Leave", "RemoveMember", "RemoveMemberItem", "Cancel" })
            {
                data.Add(command, true);
                data.Add(command, false);
            }

            return data;
        }
    }

    /// <summary>At exactly <c>expiresAt</c> every command is refused although the row says <c>Open</c>; one microsecond earlier it works.</summary>
    [Theory]
    [MemberData(nameof(GroupCommandsAtTheEnd))]
    public async Task TheEnd_IsExact(string command, bool atTheEnd)
    {
        var group = await _world.OpenGroupAsync();
        await _world.JoinOkAsync(group, _world.Sara);
        GoToEnd(group, before: atTheEnd ? TimeSpan.Zero : Microsecond);

        var result = await RunAsync(command, group, command == "Leave" ? _world.Sara : _world.Organiser);

        if (atTheEnd)
        {
            _world.ShouldBeRefused(result, "group.expired");
            group.Status.ShouldBe(GroupOrderStatus.Open);
        }
        else
        {
            result.IsSuccess.ShouldBeTrue();
        }
    }

    [Theory]
    [InlineData(GroupOrderStatus.Cancelled)]
    [InlineData(GroupOrderStatus.CheckedOut)]
    public async Task AClosedGroup_RefusesEveryCommand(GroupOrderStatus status)
    {
        foreach (var command in new[] { "SetItem", "RemoveItem", "Leave", "RemoveMember", "RemoveMemberItem", "Cancel" })
        {
            var group = await _world.OpenGroupAsync();
            await _world.JoinOkAsync(group, _world.Sara);

            // No code reaches CheckedOut before B4.
            typeof(GroupOrder).GetProperty(nameof(GroupOrder.Status))!.SetValue(group, status);

            _world.ShouldBeRefused(await RunAsync(command, group, _world.Organiser), "group.closed");
        }
    }

    [Fact]
    public async Task TheEnd_IsExact_ForJoin()
    {
        var group = await _world.OpenGroupAsync();
        GoToEnd(group, before: Microsecond);
        (await _world.JoinAsync(group, _world.Sara)).IsSuccess.ShouldBeTrue();
        _world.Forget();

        GoToEnd(group);
        _world.ShouldBeRefused(await _world.JoinAsync(group, _world.Omar), "group.expired");
        group.Status.ShouldBe(GroupOrderStatus.Open);
    }
}
