using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Zebda.Application.Gamification;
using Zebda.Application.Gamification.Groups;
using Zebda.Application.Identity.Contracts;
using Zebda.Domain.Gamification;
using Zebda.Domain.Gamification.Campaigns;
using Zebda.Domain.Gamification.Groups;

namespace Zebda.Application.Tests.Gamification;

/// <summary>P5 B3d: what an invite says before somebody joins.</summary>
public sealed class GroupInviteTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid Organiser = Guid.CreateVersion7();

    private readonly IGroupViewReader _groups = Substitute.For<IGroupViewReader>();
    private readonly ICustomerDirectory _customers = Substitute.For<ICustomerDirectory>();
    private readonly CampaignRules _rules = GroupTestWorld.Rules();
    private GroupInvite _invite;
    private string? _name = "أحمد";

    public GroupInviteTests()
    {
        _invite = new(GroupOrderStatus.Open, Now.AddSeconds(90.5), Organiser, "اطلب مع صحابك", _rules, 2);
        _groups.GetInviteAsync("K7M30X9P", Arg.Any<CancellationToken>()).Returns(_ => _invite);
        _customers.GetSummariesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(_ => _name is null
            ? new Dictionary<Guid, CustomerSummary>()
            : new Dictionary<Guid, CustomerSummary> { [Organiser] = new(Organiser, _name, CustomerAccountStatus.Active) });
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private Task<Domain.Common.Result<GroupInvitePreview>> AskAsync(string code = "K7M30X9P") =>
        new GetGroupInviteHandler(_groups, _customers, new FakeTimeProvider(Now)).HandleAsync(new(code), Ct);

    [Fact]
    public async Task AnOpenGroup_ShowsTheTextsOfItsRules()
    {
        var preview = (await AskAsync()).Value;

        preview.ShouldBe(new GroupInvitePreview(
            GroupOrderStatus.Open, "أحمد", "اطلب مع صحابك", "كل صديق يضيف منتجات بقيمة 100 جنيه على الأقل يُحسب في المكافأة.",
            "يحصل صاحب الطلب على خصم فوري من قيمة الطلب الجماعي بعد الخصومات الأخرى: 5% مع صديق واحد أو أكثر.", null, 2, false, Now.AddSeconds(90.5).UtcDateTime, 91));
        preview.ExpiresAt.Kind.ShouldBe(DateTimeKind.Utc);
    }

    [Theory]
    [InlineData(true, "كل صديق محسوب يحصل بعد توصيل الطلب على رصيد مكافآت 20 جنيه، صالح لمدة 30 يوم.")]
    [InlineData(false, null)]
    public async Task TheFriendsReward_IsOnlyNamedWhenThereIsOne(bool enabled, string? text)
    {
        _invite = _invite with { Rules = _rules with { InviteeReward = new() { Enabled = enabled, ValueType = RewardValueType.Fixed, Value = 2_000, CreditExpiryDays = 30 } } };

        (await AskAsync()).Value.InviteeRewardText.ShouldBe(text);
    }

    [Theory]
    [InlineData(GroupOrderStatus.Open, 60, GroupOrderStatus.Open, 60)]
    [InlineData(GroupOrderStatus.Open, 0, GroupOrderStatus.Expired, 0)]
    [InlineData(GroupOrderStatus.Expired, -60, GroupOrderStatus.Expired, 0)]
    [InlineData(GroupOrderStatus.Cancelled, 60, GroupOrderStatus.Cancelled, 0)]
    [InlineData(GroupOrderStatus.CheckedOut, 60, GroupOrderStatus.CheckedOut, 0)]
    public async Task EveryStatus_HasAPreview(GroupOrderStatus stored, int secondsLeft, GroupOrderStatus expected, int seconds)
    {
        _invite = _invite with { Status = stored, ExpiresAt = Now.AddSeconds(secondsLeft) };

        var preview = (await AskAsync()).Value;

        (preview.Status, preview.SecondsRemaining, preview.MemberCount).ShouldBe((expected, seconds, 2));
    }

    [Theory]
    [InlineData(4, false)]
    [InlineData(5, true)]
    [InlineData(6, true)]
    public async Task ItIsFull_WithTheMostMembersOfItsRules(int members, bool full)
    {
        _invite = _invite with { MemberCount = members };

        (await AskAsync()).Value.IsFull.ShouldBe(full);
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public async Task WithoutAName_TheOrganiserIsNamedByTheRole(string? name)
    {
        _name = name;

        (await AskAsync()).Value.OrganiserFirstName.ShouldBe("صاحب الطلب");
    }

    [Theory]
    [InlineData("k7m30x9p")]
    [InlineData("K7M3OX9P")]
    [InlineData(" k7m3ox9p ")]
    public async Task TheCode_IsReadAsPeopleTypeIt(string code) => (await AskAsync(code)).IsSuccess.ShouldBeTrue();

    [Theory]
    [InlineData("K7M30X9")]
    [InlineData("K7M30X9PP")]
    [InlineData("K7M30X9U")]
    [InlineData("كودالدعو")]
    [InlineData("K7M3\u0000X9P")]
    public async Task WhatCannotBeACode_IsNotLookedUp(string code)
    {
        (await AskAsync(code)).Error.ShouldBe(GroupErrors.NotFound);

        await _groups.DidNotReceiveWithAnyArgs().GetInviteAsync(null!, Ct);
    }

    [Fact]
    public async Task AnUnknownCode_IsNotFound()
    {
        (await AskAsync("ZZZZZZZZ")).Error.ShouldBe(GroupErrors.NotFound);

        await _customers.DidNotReceiveWithAnyArgs().GetSummariesAsync(null!, Ct);
    }
}
