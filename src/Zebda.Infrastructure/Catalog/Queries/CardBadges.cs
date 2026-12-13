using Zebda.Application.Catalog.Browse;
using Zebda.Application.Pricing.Contracts;

namespace Zebda.Infrastructure.Catalog.Queries;

/// <summary>Fills <c>promotionBadges</c> of product cards through the Pricing contract (CAT-06, P3).</summary>
internal static class CardBadges
{
    public static async Task<IReadOnlyList<ProductCard>> ApplyAsync(
        IReadOnlyList<(ProductCard Card, Guid CategoryId)> rows,
        CategorySnapshot snapshot,
        IPromotionBadgeProvider badges,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (rows.Count == 0)
        {
            return [];
        }

        var byProduct = await badges.GetBadgesAsync(
            rows.Select(r => new ProductBadgeTarget(r.Card.Id, snapshot.PathOf(r.CategoryId))).ToList(), now, cancellationToken);
        return rows.Select(r => r.Card with { PromotionBadges = byProduct.TryGetValue(r.Card.Id, out var names) ? names : [] }).ToList();
    }
}
