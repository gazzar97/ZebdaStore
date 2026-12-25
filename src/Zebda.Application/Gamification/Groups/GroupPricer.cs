using Microsoft.Extensions.Options;
using Zebda.Application.Cart.Contracts;
using Zebda.Application.Catalog.Contracts;
using Zebda.Application.Identity.Contracts;
using Zebda.Application.Ordering.Contracts;
using Zebda.Application.Pricing.Contracts;
using Zebda.Domain.Gamification.Campaigns;
using Zebda.Domain.Gamification.Evaluation;
using Zebda.Domain.Gamification.Groups;

namespace Zebda.Application.Gamification.Groups;

/// <summary>A line of the future order and the person who added it.</summary>
/// <param name="Position">Index in <see cref="Quote.Lines"/>; it runs through the whole group, so it names the line everywhere.</param>
internal sealed record GroupLine(int Position, Guid MemberId, Guid CustomerId, QuoteLineInput Input, CatalogVariantSnapshot Snapshot);

/// <param name="OrganiserReward">Piastres, a discount of the quote or credit; 0 = none.</param>
internal sealed record GroupPricing(GroupEvaluation Evaluation, PricedQuote Priced, IReadOnlyList<GroupLine> Lines, long OrganiserReward);

/// <summary>
/// The one answer to who counts, which tier is reached, what every line costs and what the organiser gets. It decides nothing itself:
/// <see cref="ICampaignType"/> decides about the group and <see cref="ICartQuoteCalculator"/> about the price.
/// </summary>
internal sealed class GroupPricer(
    ICampaignType campaignType,
    IOrderLineEvaluator lineEvaluator,
    ICartQuoteCalculator calculator,
    ICustomerDirectory customers,
    ICustomerOrderHistory orders,
    IDeviceSignals devices,
    ICatalogVariantReader catalog,
    IOptions<FraudOptions> fraud,
    TimeProvider timeProvider)
{
    private const int DeviceDays = 30;

    /// <summary>The promo code and the credit are the organiser's, who pays for everything.</summary>
    public async Task<GroupPricing> PriceAsync(GroupData group, string? promoCode, bool useCredit, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(group);

        var organiser = group.People.First(p => p.Role == GroupMemberRole.Organiser);
        var lines = await LinesAsync(group, cancellationToken);
        var evaluation = campaignType.Evaluate(await FactsAsync(group, organiser, lines, cancellationToken));

        var organiserPositions = lines.Where(l => l.MemberId == organiser.MemberId && l.Input.Issue is null).Select(l => l.Position).ToList();
        var priced = await calculator.PriceAsync(
            new CartQuoteInput(
                organiser.CustomerId,
                [.. lines.Select(l => l.Input)],
                promoCode,
                useCredit,
                GroupRewardMapping.ToQuoteReward(group.CampaignId, group.Rules, evaluation.Tier, organiserPositions)),
            cancellationToken);
        return new GroupPricing(evaluation, priced, lines, GroupRewardMapping.OrganiserAmount(group.Rules, evaluation.Tier, priced, organiserPositions));
    }

    /// <summary>In one call for the whole group, because stock and <c>maxPerOrder</c> are for the total of a variant.</summary>
    private async Task<IReadOnlyList<GroupLine>> LinesAsync(GroupData group, CancellationToken cancellationToken)
    {
        var items = group.People.SelectMany(p => p.Items, (person, item) => (Person: person, Item: item)).ToList();
        var evaluated = await lineEvaluator.EvaluateAsync([.. items.Select(i => new OrderLineItem(i.Item.VariantId, i.Item.Quantity))], cancellationToken);

        // Source, not Position: an unknown variant is left out, and from there on the two differ.
        return [.. evaluated.Select(l => new GroupLine(
            l.Input.Position, items[l.Source].Person.MemberId, items[l.Source].Person.CustomerId, GroupIssueTexts.Apply(l.Input), l.Snapshot))];
    }

    private async Task<GroupEvaluationInput> FactsAsync(GroupData group, GroupPerson organiser, IReadOnlyList<GroupLine> lines, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var members = group.People.Where(p => p.Role == GroupMemberRole.Member).ToList();
        var accounts = await customers.GetSummariesAsync([.. group.People.Select(p => p.CustomerId)], cancellationToken);
        var withDelivered = await orders.GetCustomersWithDeliveredOrderAsync([.. members.Select(m => m.CustomerId)], cancellationToken);
        var onDevice = await devices.GetCustomersAsync(
            [.. members.Select(m => m.DeviceHash).OfType<string>().Distinct()], now.AddDays(-DeviceDays), cancellationToken);
        var history = group.History;

        bool IsInactive(GroupPerson person) => accounts.GetValueOrDefault(person.CustomerId)?.Status != CustomerAccountStatus.Active;

        // The member's own row can be older than the period, because it changes only at sign-in and device registration.
        int AccountsOnDevice(GroupPerson member) => member.DeviceHash is not { } hash
            ? 0
            : (onDevice.GetValueOrDefault(hash)?.Count(c => c != member.CustomerId) ?? 0) + 1;

        return new GroupEvaluationInput(
            group.Rules,
            new OrganiserFacts(IsInactive(organiser), history.RewardedGroupsInPeriod, organiser.DeviceHash),
            [.. members.Select(m => new MemberFacts(
                m.MemberId,
                m.JoinedAt,
                IsInactive(m),
                withDelivered.Contains(m.CustomerId),
                history.CountedBefore.Contains(m.CustomerId),
                history.TimesRewardedWithOrganiser.GetValueOrDefault(m.CustomerId),
                m.DeviceHash,
                AccountsOnDevice(m),
                [.. lines.Where(l => l.MemberId == m.MemberId).Select(l => ToFact(l.Input))]))],
            await TemplateAsync(group, now, cancellationToken),
            history.WebJoinsFromOneIp,
            fraud.Value.ToLimits());
    }

    private static MemberLine ToFact(QuoteLineInput line) => new(
        line.VariantId,
        line.ProductId,
        line.CategoryPath,
        line.Quantity,
        (line.UnitSalePrice ?? line.UnitPrice) * line.Quantity,
        line.Issue is not null);

    /// <summary>Only <see cref="ParticipationRule.CopyOrganiserCart"/> asks for the template, so only it reads the products.</summary>
    private async Task<IReadOnlyList<TemplateLine>> TemplateAsync(GroupData group, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (group.Rules.Participation.Rule != ParticipationRule.CopyOrganiserCart)
        {
            return [];
        }

        var available = (await catalog.GetSnapshotsAsync([.. group.Template.Select(t => t.VariantId)], now, cancellationToken))
            .Where(s => s.IsOrderable && s.StockQty > 0)
            .Select(s => s.VariantId)
            .ToHashSet();
        return [.. group.Template.Select(t => new TemplateLine(t.VariantId, t.Quantity, available.Contains(t.VariantId)))];
    }
}
