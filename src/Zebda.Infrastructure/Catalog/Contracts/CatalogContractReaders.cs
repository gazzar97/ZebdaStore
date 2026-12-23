using Microsoft.EntityFrameworkCore;
using Zebda.Application.Catalog;
using Zebda.Application.Catalog.Abstractions;
using Zebda.Application.Catalog.Contracts;
using Zebda.Domain.Catalog;
using Zebda.Infrastructure.Catalog.Queries;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Catalog.Contracts;

/// <summary>
/// <see cref="ICatalogVariantReader"/>: variants with their product, first image and category path in two queries
/// (variants + the small category table). Orderable = variant active, product active and its category visible.
/// </summary>
internal sealed class CatalogVariantReader(ZebdaDbContext dbContext) : ICatalogVariantReader
{
    public async Task<IReadOnlyList<CatalogVariantSnapshot>> GetSnapshotsAsync(
        IReadOnlyCollection<Guid> variantIds,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(variantIds);
        if (variantIds.Count == 0)
        {
            return [];
        }

        var ids = variantIds.Distinct().ToList();
        var rows = await (from variant in dbContext.ProductVariants.AsNoTracking()
                          join product in dbContext.Products.AsNoTracking() on variant.ProductId equals product.Id
                          where ids.Contains(variant.Id)
                          select new
                          {
                              Variant = variant,
                              product.Name,
                              product.CategoryId,
                              ProductActive = product.IsActive,
                              ImageId = dbContext.ProductImages
                                  .Where(i => i.ProductId == product.Id)
                                  .OrderBy(i => i.SortOrder).ThenBy(i => i.ImageId)
                                  .Select(i => (Guid?)i.ImageId)
                                  .FirstOrDefault(),
                          })
            .ToListAsync(cancellationToken);
        if (rows.Count == 0)
        {
            return [];
        }

        var snapshot = await CategorySnapshot.LoadAsync(dbContext, cancellationToken);
        return rows.Select(r => new CatalogVariantSnapshot(
                r.Variant.Id,
                r.Variant.ProductId,
                r.Name,
                r.Variant.Name,
                r.Variant.Sku,
                r.ImageId,
                CatalogImageUrls.For(r.ImageId, ImageSize.Thumb),
                r.Variant.Price,
                r.Variant.ActiveSalePrice(now),
                r.Variant.StockQty,
                r.Variant.StockStatus switch
                {
                    StockStatus.Available => CatalogStockStatus.Available,
                    StockStatus.LowStock => CatalogStockStatus.LowStock,
                    _ => CatalogStockStatus.OutOfStock,
                },
                r.Variant.MaxPerOrder,
                r.Variant.IsActive && r.ProductActive && snapshot.Visible.Contains(r.CategoryId),
                snapshot.PathOf(r.CategoryId)))
            .ToList();
    }
}

/// <summary><see cref="ICatalogLookup"/>: names in any status and image existence.</summary>
internal sealed class CatalogLookup(ZebdaDbContext dbContext) : ICatalogLookup
{
    public async Task<IReadOnlyDictionary<Guid, string>> GetProductNamesAsync(IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken)
    {
        var ids = productIds.ToList();
        return await dbContext.Products.AsNoTracking().Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.Name, cancellationToken);
    }

    public async Task<IReadOnlyDictionary<Guid, string>> GetCategoryNamesAsync(IReadOnlyCollection<Guid> categoryIds, CancellationToken cancellationToken)
    {
        var ids = categoryIds.ToList();
        return await dbContext.Categories.AsNoTracking().Where(c => ids.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Name, cancellationToken);
    }

    public Task<bool> ImageExistsAsync(Guid imageId, CancellationToken cancellationToken) =>
        dbContext.Images.AnyAsync(i => i.Id == imageId, cancellationToken);
}

/// <summary><see cref="IOrderStock"/> over <see cref="IStockLedger"/> (caller's transaction; variants ascending, 05 §4 rule 9).</summary>
internal sealed class OrderStock(IStockLedger ledger) : IOrderStock
{
    public async Task<bool> TryDecrementAsync(Guid orderId, IReadOnlyList<OrderStockLine> lines, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(lines);
        foreach (var line in lines.GroupBy(l => l.VariantId).OrderBy(g => g.Key))
        {
            var quantity = line.Sum(l => l.Quantity);
            if (quantity <= 0)
            {
                continue;
            }

            var movement = await ledger.TryApplyAsync(line.Key, -quantity, StockMovementReason.OrderPlaced, note: null, referenceId: orderId, adminUserId: null, cancellationToken);
            if (movement is null)
            {
                return false;
            }
        }

        return true;
    }
}
