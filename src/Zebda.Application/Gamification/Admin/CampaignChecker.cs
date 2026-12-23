using Zebda.Application.Catalog.Contracts;
using Zebda.Application.Platform.Contracts;
using Zebda.Domain.Common;
using Zebda.Domain.Gamification.Campaigns;

namespace Zebda.Application.Gamification.Admin;

/// <summary>
/// The one check behind create, update and <c>validate</c>: collects every error of the clean values at once — fields,
/// rules, banner, products and categories — against the current settings.
/// </summary>
internal sealed class CampaignChecker(ICampaignType campaignType, ICatalogLookup catalog, IAppSettings settings)
{
    /// <summary>All fields and the rules.</summary>
    public async Task<CampaignRulesCheck> CheckAsync(CampaignValues values, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var errors = await CheckFieldsAsync(values, now, cancellationToken);
        if (values.Rules is null)
        {
            errors.Add(RulesMissing);
            return new(errors, []);
        }

        var cap = await settings.GetDiscountCapAsync(cancellationToken);
        var delivery = await settings.GetDeliveryAsync(cancellationToken);
        var rules = campaignType.Validate(values.Rules, new CampaignContext(CampaignFields.DurationOf(values), cap.MaxPercentBp, delivery.MinOrder));
        errors.AddRange(rules.Errors);
        await CheckEligibleItemsAsync(errors, values.Rules, cancellationToken);
        return new(errors, rules.Warnings);
    }

    /// <summary>Everything except the rules: in <c>Active</c>/<c>Paused</c> they are unchanged, and a lowered cap must not block other edits.</summary>
    public async Task<List<FieldError>> CheckFieldsAsync(CampaignValues values, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var errors = CampaignFields.Validate(values, now).ToList();
        if (values.BannerImageId is { } imageId && !await catalog.ImageExistsAsync(imageId, cancellationToken))
        {
            errors.Add(new("bannerImageId", "الصورة غير موجودة"));
        }

        return errors;
    }

    public static FieldError RulesMissing { get; } = new("rules", CampaignFields.RulesRequired);

    /// <summary>Products and categories must exist, in any status; lists that are already refused for their size are not looked up.</summary>
    private async Task CheckEligibleItemsAsync(List<FieldError> errors, CampaignRules rules, CancellationToken cancellationToken)
    {
        if (rules is not { Version: CampaignRules.CurrentVersion, Participation: { Rule: ParticipationRule.EligibleProducts } participation })
        {
            return;
        }

        if (participation.EligibleProductIds is { Count: > 0 and <= GroupOrderCampaignType.MaxEligibleItems } products)
        {
            var known = await catalog.GetProductNamesAsync(products, cancellationToken);
            if (!products.All(known.ContainsKey))
            {
                errors.Add(new("rules.participation.eligibleProductIds", "منتج غير موجود"));
            }
        }

        if (participation.EligibleCategoryIds is { Count: > 0 and <= GroupOrderCampaignType.MaxEligibleItems } categories)
        {
            var known = await catalog.GetCategoryNamesAsync(categories, cancellationToken);
            if (!categories.All(known.ContainsKey))
            {
                errors.Add(new("rules.participation.eligibleCategoryIds", "قسم غير موجود"));
            }
        }
    }
}
