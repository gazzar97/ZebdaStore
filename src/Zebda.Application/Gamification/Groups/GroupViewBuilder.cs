using Microsoft.Extensions.Options;
using Zebda.Application.Identity.Contracts;
using Zebda.Application.Ordering.Contracts;
using Zebda.Application.Pricing.Contracts;
using Zebda.Domain.Common;
using Zebda.Domain.Gamification;
using Zebda.Domain.Gamification.Campaigns;
using Zebda.Domain.Gamification.Evaluation;
using Zebda.Domain.Gamification.Groups;

namespace Zebda.Application.Gamification.Groups;

/// <summary>
/// The one answer to what a person of a group may see (08 §8), for every endpoint that returns a group. <see cref="GroupData"/> and
/// <see cref="GroupPricing"/> hold customer ids, phones, reasons and the organiser's credit, so only named fields leave this class.
/// No lock and no write.
/// </summary>
internal sealed class GroupViewBuilder(
    IGroupDataReader groupData,
    IGroupViewReader groups,
    GroupPricer pricer,
    ICustomerDirectory customers,
    IOrderStatusReader orders,
    IOptions<GroupOrderOptions> options,
    TimeProvider timeProvider)
{
    /// <summary><c>group.not_found</c> also for a caller who is not, or no longer, in the group.</summary>
    public async Task<Result<GroupOrderResponse>> BuildAsync(Guid groupOrderId, Guid customerId, CancellationToken cancellationToken)
    {
        var now = UtcTime.ToStored(timeProvider.GetUtcNow());
        var group = await groupData.LoadAsync(groupOrderId, now, cancellationToken);
        if (group?.People.FirstOrDefault(p => p.CustomerId == customerId) is not { } viewer)
        {
            return GroupErrors.NotFound;
        }

        // After the people and never before them: a group that is still open here was open when they were read, so its items are complete.
        if (await groups.GetHeadAsync(groupOrderId, cancellationToken) is not { } head)
        {
            return GroupErrors.NotFound;
        }

        var status = GroupOrder.StatusAt(head.Status, head.ExpiresAt, now);

        // Without the code and the credit of the organiser: the group quote knows them (B4).
        var pricing = status == GroupOrderStatus.Open ? await pricer.PriceAsync(group, promoCode: null, useCredit: false, cancellationToken) : null;
        var orderStatus = head.OrderId is { } orderId ? await orders.GetAsync(orderId, cancellationToken) : null;
        var accounts = await customers.GetSummariesAsync([.. group.People.Select(p => p.CustomerId)], cancellationToken);
        string NameOf(GroupPerson person) => GroupTexts.Name(person.Role, accounts.GetValueOrDefault(person.CustomerId)?.FirstName);

        var organiser = group.People.First(p => p.Role == GroupMemberRole.Organiser);
        var isOrganiser = viewer.Role == GroupMemberRole.Organiser;
        var hasItems = status is GroupOrderStatus.Open or GroupOrderStatus.CheckedOut;
        var rules = group.Rules;
        var limitReached = pricing?.Evaluation.NoReward == NoRewardReason.OrganiserLimitReached;
        return new GroupOrderResponse(
            groupOrderId,
            status,
            head.InviteCode,
            options.Value.InviteUrl(head.InviteCode),
            head.ExpiresAt.UtcDateTime,
            SecondsRemaining(status, head.ExpiresAt, now),
            new GroupCampaign(
                group.CampaignId,
                head.CampaignTitle,
                CampaignSummary.Friend(rules.Participation, rules.Eligibility.Invitees),
                CampaignSummary.Organiser(rules.OrganiserReward, rules.Group.MaxMembers),
                CampaignSummary.InviteeOrNull(rules.InviteeReward)),
            new GroupOrganiser(NameOf(organiser)),
            viewer.Role,
            viewer.MemberId,
            CanManage: isOrganiser && status == GroupOrderStatus.Open,
            group.People.Count(p => p.Role == GroupMemberRole.Member),
            rules.Group.MaxMembers,
            [.. group.People.Select(p => ToRow(p, NameOf(p), hasItems ? p.Items.Count : 0, isOrganiser || p.MemberId == viewer.MemberId, rules, pricing))],
            isOrganiser && pricing is not null ? ToReward(rules, pricing, organiser) : null,
            isOrganiser && pricing is not null ? new GroupTotals(pricing.Priced.Quote.Subtotal, pricing.Priced.Quote.Subtotal - pricing.Priced.Quote.DiscountTotal) : null,
            isOrganiser && pricing is not null ? limitReached : null,

            // The same for every member and for no other cause, or it would tell them whether the others count (D-075).
            !isOrganiser && limitReached ? GroupTexts.NoReward : null,
            isOrganiser ? head.OrderId : null,
            orderStatus);
    }

    /// <summary>Rounded up, so 0 never appears while the group still works.</summary>
    public static int SecondsRemaining(GroupOrderStatus status, DateTimeOffset expiresAt, DateTimeOffset now) => status == GroupOrderStatus.Open
        ? (int)(((expiresAt - now).Ticks + TimeSpan.TicksPerSecond - 1) / TimeSpan.TicksPerSecond)
        : 0;

    /// <param name="isVisible">The viewer's own row, or any row for the organiser.</param>
    /// <param name="pricing"><c>null</c> when the group is not open; the prices are then on the order, if there is one.</param>
    private static GroupMember ToRow(GroupPerson person, string firstName, int itemCount, bool isVisible, CampaignRules rules, GroupPricing? pricing)
    {
        var row = new GroupMember(person.MemberId, firstName, person.Role, itemCount, JoinedVia: null, Subtotal: null, Qualification: null, Items: null);
        if (!isVisible)
        {
            return row;
        }

        row = row with { JoinedVia = person.JoinedVia };
        if (pricing is null)
        {
            return row;
        }

        var lines = LinesOf(person, pricing);
        return row with
        {
            Subtotal = lines.Where(l => l.Issue is null).Sum(l => l.LineSubtotal),
            Qualification = person.Role == GroupMemberRole.Organiser
                ? null
                : GroupTexts.Qualification(pricing.Evaluation.Members.First(m => m.MemberId == person.MemberId), rules.Participation.Rule),
            Items = lines,
        };
    }

    private static List<QuoteLine> LinesOf(GroupPerson person, GroupPricing pricing) =>
        [.. pricing.Lines.Where(l => l.MemberId == person.MemberId).Select(l => pricing.Priced.Quote.Lines[l.Position])];

    private static GroupReward ToReward(CampaignRules rules, GroupPricing pricing, GroupPerson organiser)
    {
        var (reward, evaluation) = (rules.OrganiserReward, pricing.Evaluation);
        return new GroupReward(
            evaluation.QualifyingMembers,
            evaluation.Tier is { } tier
                ? new GroupCurrentTier(
                    tier.QualifyingMembers,
                    CampaignSummary.Tier(reward, tier),
                    pricing.OrganiserReward,
                    GroupRewardMapping.KindOf(reward),
                    LosesToOtherDiscounts(reward, pricing, organiser) ? GroupTexts.RewardNotAdded : null)
                : null,
            evaluation.NextTier is { } next
                ? new GroupNextTier(next.QualifyingMembers, CampaignSummary.Tier(reward, next), next.QualifyingMembers - evaluation.QualifyingMembers)
                : null);
    }

    /// <summary>An instant reward is also 0 when there is nothing to discount: then no other discount is to blame.</summary>
    private static bool LosesToOtherDiscounts(OrganiserReward reward, GroupPricing pricing, GroupPerson organiser) =>
        reward.Kind == OrganiserRewardKind.Instant
        && pricing.OrganiserReward == 0
        && pricing.Priced.Quote.DiscountTotal > 0
        && (reward.Basis == RewardBasis.GroupSubtotal || LinesOf(organiser, pricing).Exists(l => l.Issue is null));
}
