using Zebda.Application.Pricing.Contracts;
using Zebda.Domain.Pricing;

namespace Zebda.Application.Pricing.Badges;

/// <summary>
/// <c>promotionBadges</c> (06 §2.3, CAT-06): names of the live <c>Product</c> promotions targeting the product and the
/// live <c>Category</c> promotions targeting its category or an ancestor, by priority then id, at most 3.
/// <c>Cart</c> promotions and promo codes are never badges; <c>min_subtotal</c> is not considered.
/// </summary>
internal sealed class PromotionBadgeProvider(IPromotionReader promotions) : IPromotionBadgeProvider
{
    public const int MaxBadges = 3;

    public async Task<IReadOnlyDictionary<Guid, IReadOnlyList<string>>> GetBadgesAsync(
        IReadOnlyList<ProductBadgeTarget> products,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(products);

        var badges = new Dictionary<Guid, IReadOnlyList<string>>();
        if (products.Count == 0)
        {
            return badges;
        }

        var live = (await promotions.GetLiveAsync(now, cancellationToken))
            .Where(p => p.Scope is PromotionScope.Product or PromotionScope.Category)
            .OrderBy(p => p.Priority)
            .ThenBy(p => p.Id)
            .Select(p => (Rule: p, Targets: p.TargetIds.ToHashSet()))
            .ToList();

        foreach (var product in products)
        {
            badges[product.ProductId] = live
                .Where(p => p.Rule.Scope == PromotionScope.Product
                    ? p.Targets.Contains(product.ProductId)
                    : product.CategoryPath.Any(p.Targets.Contains))
                .Select(p => p.Rule.Name)
                .Take(MaxBadges)
                .ToList();
        }

        return badges;
    }
}
