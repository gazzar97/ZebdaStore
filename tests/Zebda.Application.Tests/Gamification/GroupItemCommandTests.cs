using Zebda.Application.Gamification.Groups;
using Zebda.Domain.Gamification.Campaigns;
using Zebda.Domain.Gamification.Groups;

namespace Zebda.Application.Tests.Gamification;

/// <summary>P5 B3a: items, leaving, removing and cancelling.</summary>
public sealed class GroupItemCommandTests
{
    private readonly GroupTestWorld _world = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<(GroupOrder Group, GroupOrderMember Sara)> GroupWithSaraAsync(CampaignRules? rules = null)
    {
        var group = await _world.OpenGroupAsync(campaign: rules is null ? null : _world.AddCampaign(rules));
        return (group, await _world.JoinOkAsync(group, _world.Sara));
    }

    /// <summary>Every step repairs exactly one fault, so each request fails the named check and all later ones.</summary>
    [Fact]
    public async Task SetItem_ChecksInOrder()
    {
        var (group, sara) = await GroupWithSaraAsync(GroupTestWorld.Rules(maxMemberSubtotal: 10_000));
        for (var i = 0; i < 50; i++)
        {
            await _world.SetOkAsync(group, _world.Sara, _world.Product(price: 200), 1);
        }

        var id = Guid.CreateVersion7();
        _world.ShouldBeRefused(await _world.SetAsync(group, _world.Sara, id, 0), "common.validation_failed");
        _world.ShouldBeRefused(await _world.SetAsync(group, _world.Sara, id, 1_000), "common.validation_failed");
        _world.ShouldBeRefused(await _world.SetAsync(group, _world.Sara, id, 3), "common.not_found");
        _world.Product(5_000, stock: 1, maxPerOrder: 2, orderable: false, id: id);
        _world.ShouldBeRefused(await _world.SetAsync(group, _world.Sara, id, 3), "cart.item_unavailable");
        _world.Product(5_000, stock: 1, maxPerOrder: 2, id: id);
        _world.ShouldBeRefused(await _world.SetAsync(group, _world.Sara, id, 3), "cart.max_per_order_exceeded");
        _world.Product(5_000, stock: 1, maxPerOrder: 3, id: id);
        _world.ShouldBeRefused(await _world.SetAsync(group, _world.Sara, id, 3), "cart.item_out_of_stock");
        _world.Product(5_000, stock: 3, maxPerOrder: 3, id: id);
        _world.ShouldBeRefused(await _world.SetAsync(group, _world.Sara, id, 3), "group.member_spend_limit");
        _world.Product(0, stock: 3, maxPerOrder: 3, id: id);
        _world.ShouldBeRefused(await _world.SetAsync(group, _world.Sara, id, 3), "cart.line_limit_reached");
        (await _world.RemoveItem.HandleAsync(new(_world.Sara, group.Id, group.Items.First(i => i.MemberId == sara.Id).VariantId), Ct)).IsSuccess.ShouldBeTrue();
        await _world.SetOkAsync(group, _world.Sara, id, 3);
    }

    /// <summary>The state of the group comes before the operation's own checks.</summary>
    [Fact]
    public async Task TheState_ComesBeforeTheOwnChecks()
    {
        var (group, _) = await GroupWithSaraAsync();
        _world.Time.SetUtcNow(group.ExpiresAt);

        _world.ShouldBeRefused(await _world.SetAsync(group, _world.Sara, Guid.CreateVersion7(), 0), "group.expired");
        _world.ShouldBeRefused(await _world.Leave.HandleAsync(new(_world.Organiser, group.Id), Ct), "group.expired");
        _world.ShouldBeRefused(await _world.RemoveMember.HandleAsync(new(_world.Organiser, group.Id, Guid.CreateVersion7()), Ct), "group.expired");
        _world.ShouldBeRefused(await _world.RemoveMemberItem.HandleAsync(new(_world.Organiser, group.Id, Guid.CreateVersion7(), Guid.CreateVersion7()), Ct), "group.expired");
    }

    /// <summary>AC 9: A has 3 of a product with a limit of 5.</summary>
    [Theory]
    [InlineData(true, "cart.max_per_order_exceeded")]
    [InlineData(false, "cart.item_out_of_stock")]
    public async Task Limits_AreForTheWholeGroup(bool maxPerOrder, string code)
    {
        var (group, _) = await GroupWithSaraAsync();
        var rice = maxPerOrder ? _world.Product(maxPerOrder: 5) : _world.Product(stock: 5);
        await _world.SetOkAsync(group, _world.Organiser, rice, 3);

        _world.ShouldBeRefused(await _world.SetAsync(group, _world.Sara, rice, 3), code);
        await _world.SetOkAsync(group, _world.Sara, rice, 1);

        // Her own old quantity is replaced, not added.
        await _world.SetOkAsync(group, _world.Sara, rice, 2);
        _world.ShouldBeRefused(await _world.SetAsync(group, _world.Organiser, rice, 4), code);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task LoweringKeepingAndRemoving_AlwaysWork(bool maxPerOrder)
    {
        var (group, sara) = await GroupWithSaraAsync(GroupTestWorld.Rules(maxMemberSubtotal: 10_000));
        var rice = _world.Product();
        await _world.SetOkAsync(group, _world.Organiser, rice, 3);
        await _world.SetOkAsync(group, _world.Sara, rice, 4);

        // Now over the limit of the product, and at the new price also over the spend limit.
        _world.Product(price: 9_000, stock: maxPerOrder ? 100 : 1, maxPerOrder: maxPerOrder ? 1 : null, id: rice);
        await _world.SetOkAsync(group, _world.Sara, rice, 4);
        await _world.SetOkAsync(group, _world.Sara, rice, 3);
        group.FindItem(sara.Id, rice)!.Quantity.ShouldBe(3);
        _world.Product(orderable: false, id: rice);
        await _world.SetOkAsync(group, _world.Sara, rice, 1);
        _world.ForgetProduct(rice);
        (await _world.RemoveItem.HandleAsync(new(_world.Sara, group.Id, rice), Ct)).IsSuccess.ShouldBeTrue();
        group.FindItem(sara.Id, rice).ShouldBeNull();
    }

    /// <summary>
    /// 100,000 per member. Sara has 60,000 at a sale price and 20,000 of a product that is now unavailable, so 20,000 are left.
    /// </summary>
    [Theory]
    [InlineData(19_999, null, true)]
    [InlineData(20_000, null, true)]
    [InlineData(20_001, null, false)]
    [InlineData(30_000, 20_000L, true)]
    [InlineData(30_000, 20_001L, false)]
    public async Task SpendLimit_CountsAllLinesOfTheMember(long price, long? sale, bool allowed)
    {
        var (group, _) = await GroupWithSaraAsync();
        await _world.SetOkAsync(group, _world.Sara, _world.Product(price: 40_000, sale: 30_000), 2);
        var gone = _world.Product(price: 20_000);
        await _world.SetOkAsync(group, _world.Sara, gone, 1);
        _world.Product(price: 20_000, orderable: false, id: gone);
        var next = _world.Product(price, sale);

        // Never for the organiser, whose items do not count for the member either.
        await _world.SetOkAsync(group, _world.Organiser, next, 50);
        var result = await _world.SetAsync(group, _world.Sara, next, 1);

        if (allowed)
        {
            result.IsSuccess.ShouldBeTrue();
        }
        else
        {
            _world.ShouldBeRefused(result, "group.member_spend_limit");
        }
    }

    [Fact]
    public async Task SpendLimit_IsOptional_AndSkipsAProductThatIsGone()
    {
        var (group, _) = await GroupWithSaraAsync(GroupTestWorld.Rules(maxMemberSubtotal: null));
        await _world.SetOkAsync(group, _world.Sara, _world.Product(price: 5_000_000), 9);

        var (limited, _) = await GroupWithSaraAsync(GroupTestWorld.Rules(maxMemberSubtotal: 10_000));
        var gone = _world.Product(price: 9_000);
        await _world.SetOkAsync(limited, _world.Sara, gone, 1);
        _world.ForgetProduct(gone);
        await _world.SetOkAsync(limited, _world.Sara, _world.Product(price: 10_000), 1);
    }

    [Fact]
    public async Task ItemsChanged_SaysWhoDidIt_AndANoOpWritesNothing()
    {
        var (group, sara) = await GroupWithSaraAsync();
        var rice = _world.Product();

        (await _world.SetAsync(group, _world.Sara, rice, 1)).IsSuccess.ShouldBeTrue();
        (await _world.SetAsync(group, _world.Sara, rice, 3)).IsSuccess.ShouldBeTrue();
        (await _world.SetAsync(group, _world.Organiser, rice, 2)).IsSuccess.ShouldBeTrue();
        (await _world.RemoveMemberItem.HandleAsync(new(_world.Organiser, group.Id, sara.Id, rice), Ct)).IsSuccess.ShouldBeTrue();
        (await _world.RemoveItem.HandleAsync(new(_world.Organiser, group.Id, rice), Ct)).IsSuccess.ShouldBeTrue();

        _world.EventTexts().ShouldBe(
        [
            $"ItemsChanged of Sara {{\"variantId\":\"{rice}\",\"from\":0,\"to\":1,\"by\":\"Member\"}}",
            $"ItemsChanged of Sara {{\"variantId\":\"{rice}\",\"from\":1,\"to\":3,\"by\":\"Member\"}}",
            $"ItemsChanged of Organiser {{\"variantId\":\"{rice}\",\"from\":0,\"to\":2,\"by\":\"Member\"}}",
            $"ItemsChanged of Sara {{\"variantId\":\"{rice}\",\"from\":3,\"to\":0,\"by\":\"Organiser\"}}",
            $"ItemsChanged of Organiser {{\"variantId\":\"{rice}\",\"from\":2,\"to\":0,\"by\":\"Member\"}}",
        ]);
        await _world.SetOkAsync(group, _world.Sara, rice, 2);

        (await _world.SetAsync(group, _world.Sara, rice, 2)).IsSuccess.ShouldBeTrue();
        (await _world.RemoveItem.HandleAsync(new(_world.Sara, group.Id, Guid.CreateVersion7()), Ct)).IsSuccess.ShouldBeTrue();
        (await _world.RemoveMemberItem.HandleAsync(new(_world.Organiser, group.Id, sara.Id, Guid.CreateVersion7()), Ct)).IsSuccess.ShouldBeTrue();

        _world.Events.ShouldBeEmpty();
        _world.Saves.ShouldBe(0);
    }

    [Fact]
    public async Task ItemsChangedAt_MovesOnlyWhenAMemberChangesOwnItems()
    {
        var (group, sara) = await GroupWithSaraAsync();
        var rice = _world.Product();
        await _world.SetOkAsync(group, _world.Organiser, rice, 1);
        group.ItemsChangedAt.ShouldBeNull();

        await _world.SetOkAsync(group, _world.Sara, rice, 1);
        group.ItemsChangedAt.ShouldBe(GroupTestWorld.Now);

        _world.Time.Advance(TimeSpan.FromMinutes(1));
        (await _world.RemoveMemberItem.HandleAsync(new(_world.Organiser, group.Id, sara.Id, rice), Ct)).IsSuccess.ShouldBeTrue();
        group.ItemsChangedAt.ShouldBe(GroupTestWorld.Now);
    }

    [Fact]
    public async Task RemoveMemberItem_UnknownMember_IsNotFound()
    {
        var (group, _) = await GroupWithSaraAsync();

        _world.ShouldBeRefused(await _world.RemoveMemberItem.HandleAsync(new(_world.Organiser, group.Id, Guid.CreateVersion7(), group.Items[0].VariantId), Ct), "common.not_found");
    }

    [Fact]
    public async Task Leave_DeletesTheItems_AndTheMemberMayComeBack()
    {
        var (group, sara) = await GroupWithSaraAsync();
        await _world.SetOkAsync(group, _world.Sara, _world.Product(), 1);
        await _world.SetOkAsync(group, _world.Sara, _world.Product(), 5);
        await _world.JoinOkAsync(group, _world.Omar);
        _world.Time.Advance(TimeSpan.FromMinutes(1));

        _world.ShouldBeRefused(await _world.Leave.HandleAsync(new(_world.Organiser, group.Id), Ct), "group.organiser_cannot_leave");
        (await _world.Leave.HandleAsync(new(_world.Sara, group.Id), Ct)).IsSuccess.ShouldBeTrue();

        sara.Status.ShouldBe(GroupMemberStatus.Left);
        group.Items.ShouldHaveSingleItem();
        _world.EventTexts().ShouldBe(["MemberLeft of Sara {\"lines\":2}"]);
        _world.Forget();
        _world.ShouldBeRefused(await _world.Leave.HandleAsync(new(_world.Sara, group.Id), Ct), "group.not_found");

        (await _world.JoinAsync(group, _world.Sara)).IsSuccess.ShouldBeTrue();
        group.Members[^1].Id.ShouldBe(sara.Id);
        _world.EventTexts().ShouldBe(["MemberJoined of Sara {\"joinedVia\":\"App\",\"rejoined\":true}"]);
    }

    [Fact]
    public async Task RemoveMember_IsFinal_AndLeavesWhoAlreadyLeftAlone()
    {
        var (group, sara) = await GroupWithSaraAsync();
        var omar = await _world.JoinOkAsync(group, _world.Omar);
        await _world.SetOkAsync(group, _world.Sara, _world.Product(), 1);
        var remove = _world.RemoveMember;

        _world.ShouldBeRefused(await remove.HandleAsync(new(_world.Organiser, group.Id, Guid.CreateVersion7()), Ct), "common.not_found");
        _world.ShouldBeRefused(await remove.HandleAsync(new(_world.Organiser, group.Id, group.ActiveMember(_world.Organiser)!.Id), Ct), "common.not_found");
        (await remove.HandleAsync(new(_world.Organiser, group.Id, sara.Id), Ct)).IsSuccess.ShouldBeTrue();

        sara.Status.ShouldBe(GroupMemberStatus.Removed);
        group.Items.ShouldHaveSingleItem();
        _world.EventTexts().ShouldBe(["MemberRemoved of Sara {\"lines\":1}"]);

        (await _world.Leave.HandleAsync(new(_world.Omar, group.Id), Ct)).IsSuccess.ShouldBeTrue();
        _world.Forget();
        (await remove.HandleAsync(new(_world.Organiser, group.Id, sara.Id), Ct)).IsSuccess.ShouldBeTrue();
        (await remove.HandleAsync(new(_world.Organiser, group.Id, omar.Id), Ct)).IsSuccess.ShouldBeTrue();
        omar.Status.ShouldBe(GroupMemberStatus.Left);
        (_world.Events.Count, _world.Saves).ShouldBe((0, 0));
        _world.ShouldBeRefused(await _world.JoinAsync(group, _world.Sara), "group.member_removed");
        (await _world.JoinAsync(group, _world.Omar)).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task Cancel_PutsTheOrganisersItemsBack()
    {
        var (group, _) = await GroupWithSaraAsync();
        var (rice, oil) = (_world.Product(), group.Items[0].VariantId);
        await _world.SetOkAsync(group, _world.Organiser, rice, 900);
        await _world.SetOkAsync(group, _world.Sara, rice, 5);
        _world.FillCart(_world.Organiser, (rice, 100));
        _world.Time.Advance(TimeSpan.FromMinutes(30));

        (await _world.Cancel.HandleAsync(new(_world.Organiser, group.Id), Ct)).IsSuccess.ShouldBeTrue();

        (group.Status, group.Items.Count, group.CloseReason).ShouldBe((GroupOrderStatus.Cancelled, 0, null));
        _world.CartText(_world.Organiser).ShouldBe(GroupTestWorld.Text([(rice, 999), (oil, 1)]));
        _world.CartRows[_world.Organiser].Items.Single(i => i.VariantId == oil).AddedAt.ShouldBe(GroupTestWorld.Now);
        _world.CartText(_world.Sara).ShouldBe("no cart");
        _world.Steps.ShouldBe(["lock group", "lock cart", "save", "commit"]);
        _world.EventTexts().ShouldBe(["Cancelled of Organiser {\"members\":1,\"by\":\"Organiser\"}"]);
        _world.Forget();
        _world.ShouldBeRefused(await _world.Cancel.HandleAsync(new(_world.Organiser, group.Id), Ct), "group.closed");
        _world.CartText(_world.Organiser).ShouldBe(GroupTestWorld.Text([(rice, 999), (oil, 1)]));
    }

    [Fact]
    public async Task Cancel_WithoutItems_DoesNotTouchTheCart()
    {
        var group = await _world.OpenGroupAsync(_world.Sara);
        (await _world.RemoveItem.HandleAsync(new(_world.Sara, group.Id, group.Items[0].VariantId), Ct)).IsSuccess.ShouldBeTrue();
        _world.Forget();

        (await _world.Cancel.HandleAsync(new(_world.Sara, group.Id), Ct)).IsSuccess.ShouldBeTrue();

        _world.Steps.ShouldBe(["lock group", "save", "commit"]);
    }

    [Fact]
    public async Task DeletionBlocker_BlocksTheOrganiserOfAnOpenGroupOnly()
    {
        var (group, _) = await GroupWithSaraAsync();

        (await _world.DeletionBlocker.IsBlockingAsync(_world.Organiser, Ct)).ShouldBeTrue();
        (await _world.DeletionBlocker.IsBlockingAsync(_world.Sara, Ct)).ShouldBeFalse();
        _world.Time.SetUtcNow(group.ExpiresAt);
        (await _world.DeletionBlocker.IsBlockingAsync(_world.Organiser, Ct)).ShouldBeFalse();
    }
}
