using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Zebda.Application.Abstractions;
using Zebda.Application.Catalog;
using Zebda.Application.Catalog.Browse;
using Zebda.Application.Common.Paging;
using Zebda.Application.Gamification.Contracts;
using Zebda.Application.Pricing.Contracts;
using Zebda.Domain.Catalog;
using Zebda.Domain.Common;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Catalog.Queries;

/// <summary>
/// <c>GET /categories</c>: visible categories with ≥ 1 visible product in their subtree, flattened in tree order
/// (docs/06 §2.3).
/// </summary>
internal sealed class ListCategoriesQueryHandler(ZebdaDbContext dbContext)
    : IQueryHandler<ListCategoriesQuery, IReadOnlyList<CategoryResponse>>
{
    public async Task<IReadOnlyList<CategoryResponse>> HandleAsync(ListCategoriesQuery query, CancellationToken cancellationToken) =>
        await PublicCategories.LoadAsync(dbContext, cancellationToken);
}

/// <summary><c>GET /home</c>: top-level categories + on-sale and newest cards, each ≤ <c>Catalog:Home:SectionSize</c>, + live campaigns.</summary>
internal sealed class GetHomeQueryHandler(
    ZebdaDbContext dbContext,
    IOptions<CatalogHomeOptions> options,
    IPromotionBadgeProvider badges,
    IActiveCampaigns campaigns,
    TimeProvider timeProvider)
    : IQueryHandler<GetHomeQuery, HomeResponse>
{
    public async Task<HomeResponse> HandleAsync(GetHomeQuery query, CancellationToken cancellationToken)
    {
        var snapshot = await CategorySnapshot.LoadAsync(dbContext, cancellationToken);
        var categories = await PublicCategories.LoadAsync(dbContext, cancellationToken, snapshot);
        var visible = snapshot.Visible.ToArray();
        var now = timeProvider.GetUtcNow();
        var size = options.Value.SectionSize;

        var onSale = await ProductCardQuery.FirstAsync(
            dbContext, new ProductCardFilter(visible, [], OnSale: true, ProductSort.Newest), snapshot, badges, now, size, cancellationToken);
        var newest = await ProductCardQuery.FirstAsync(
            dbContext, new ProductCardFilter(visible, [], OnSale: false, ProductSort.Newest), snapshot, badges, now, size, cancellationToken);

        return new HomeResponse(
            categories.Where(c => c.Depth == 1).ToList(), onSale, newest, await campaigns.GetAsync(HomeResponse.MaxCampaigns, cancellationToken));
    }
}

/// <summary><c>GET /products</c>: subtree, Arabic text (every token, D-038), on-sale filter, sort and stable paging.</summary>
internal sealed class ListProductsQueryHandler(ZebdaDbContext dbContext, IPromotionBadgeProvider badges, TimeProvider timeProvider)
    : IQueryHandler<ListProductsQuery, PagedResponse<ProductCard>>
{
    public async Task<PagedResponse<ProductCard>> HandleAsync(ListProductsQuery query, CancellationToken cancellationToken)
    {
        var snapshot = await CategorySnapshot.LoadAsync(dbContext, cancellationToken);
        var categoryIds = query.CategoryId is { } categoryId ? snapshot.VisibleSubtree(categoryId) : snapshot.Visible.ToArray();
        var tokens = ArabicText.Tokens(query.Q);
        ProductSort? requested = ProductSorts.TryParse(query.Sort, out var parsed) ? parsed : null;
        var sort = ProductSorts.Effective(requested, tokens.Count > 0);

        var (items, total) = await ProductCardQuery.PageAsync(
            dbContext,
            new ProductCardFilter(categoryIds, tokens, query.OnSale == true, sort),
            snapshot,
            badges,
            timeProvider.GetUtcNow(),
            query.Page,
            query.PageSize,
            cancellationToken);
        return new PagedResponse<ProductCard>(items, query.Page, query.PageSize, total);
    }
}

/// <summary><c>GET /products/{id}</c>: visible product, active variants in order, images with three URLs; else 404.</summary>
internal sealed class GetProductQueryHandler(ZebdaDbContext dbContext, IPromotionBadgeProvider badges, TimeProvider timeProvider)
    : IQueryHandler<GetProductQuery, Result<ProductDetails>>
{
    public async Task<Result<ProductDetails>> HandleAsync(GetProductQuery query, CancellationToken cancellationToken)
    {
        var product = await dbContext.Products.AsNoTracking().Include(p => p.Images).FirstOrDefaultAsync(p => p.Id == query.Id, cancellationToken);
        if (product is null || !product.IsActive)
        {
            return CatalogErrors.NotFound;
        }

        var snapshot = await CategorySnapshot.LoadAsync(dbContext, cancellationToken);
        if (!snapshot.Visible.Contains(product.CategoryId))
        {
            return CatalogErrors.NotFound;
        }

        var variants = await dbContext.ProductVariants.AsNoTracking()
            .Where(v => v.ProductId == product.Id && v.IsActive)
            .OrderBy(v => v.SortOrder).ThenBy(v => v.Id)
            .ToListAsync(cancellationToken);
        if (variants.Count == 0)
        {
            return CatalogErrors.NotFound;
        }

        var now = timeProvider.GetUtcNow();
        var productBadges = await badges.GetBadgesAsync([new ProductBadgeTarget(product.Id, snapshot.PathOf(product.CategoryId))], now, cancellationToken);
        return new ProductDetails(
            product.Id,
            product.Name,
            product.Description,
            product.CategoryId,
            snapshot.ById[product.CategoryId].Name,
            product.Images.Select(i => CatalogImageUrls.Set(i.ImageId)).ToList(),
            variants.Select(v => new ProductVariantResponse(
                v.Id,
                v.Name,
                v.Price,
                v.ActiveSalePrice(now),
                v.IsSaleActive(now) ? v.SaleEndsAt?.UtcDateTime : null,
                v.StockStatus,
                v.MaxPerOrder)).ToList(),
            productBadges.TryGetValue(product.Id, out var names) ? names : []);
    }
}

internal static class PublicCategories
{
    public static async Task<IReadOnlyList<CategoryResponse>> LoadAsync(ZebdaDbContext dbContext, CancellationToken cancellationToken, CategorySnapshot? snapshot = null)
    {
        snapshot ??= await CategorySnapshot.LoadAsync(dbContext, cancellationToken);
        var withProducts = await dbContext.Products.AsNoTracking()
            .Where(p => p.IsActive && dbContext.ProductVariants.Any(v => v.ProductId == p.Id && v.IsActive))
            .Select(p => p.CategoryId)
            .Distinct()
            .ToListAsync(cancellationToken);

        // A visible category with a visible product makes itself and its ancestors non-empty.
        var nonEmpty = new HashSet<Guid>();
        foreach (var id in withProducts.Where(snapshot.Visible.Contains))
        {
            Guid? current = id;
            while (current is { } node && nonEmpty.Add(node))
            {
                current = snapshot.Tree.ParentOf(node);
            }
        }

        return snapshot.InTreeOrder()
            .Where(c => snapshot.Visible.Contains(c.Id) && nonEmpty.Contains(c.Id))
            .Select(c => new CategoryResponse(
                c.Id,
                c.ParentId,
                c.Name,
                c.Slug,
                CatalogImageUrls.For(c.ImageId, ImageSize.Thumb),
                c.SortOrder,
                snapshot.Tree.Depth(c.Id)))
            .ToList();
    }
}
