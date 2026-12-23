using System.Data.Common;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NpgsqlTypes;
using Zebda.Application.Abstractions;
using Zebda.Application.Catalog;
using Zebda.Application.Catalog.Abstractions;
using Zebda.Application.Catalog.Admin;
using Zebda.Application.Common;
using Zebda.Application.Common.Paging;
using Zebda.Application.Identity.Contracts;
using Zebda.Domain.Catalog;
using Zebda.Domain.Common;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Catalog.Queries;

/// <summary><c>GET /admin/categories</c>: every category (any status) in tree order with the direct product count.</summary>
internal sealed class AdminListCategoriesQueryHandler(ZebdaDbContext dbContext)
    : IQueryHandler<AdminListCategoriesQuery, IReadOnlyList<AdminCategoryResponse>>
{
    public async Task<IReadOnlyList<AdminCategoryResponse>> HandleAsync(AdminListCategoriesQuery query, CancellationToken cancellationToken)
    {
        var categories = await dbContext.Categories.AsNoTracking().ToListAsync(cancellationToken);
        var counts = await AdminCategoryCounts.LoadAsync(dbContext, null, cancellationToken);
        var tree = new CategoryTree(categories.Select(c => (c.Id, c.ParentId)));
        var byId = categories.ToDictionary(c => c.Id);

        return tree.InTreeOrder((a, b) =>
            {
                var bySort = byId[a].SortOrder.CompareTo(byId[b].SortOrder);
                return bySort != 0 ? bySort : string.CompareOrdinal(byId[a].Name, byId[b].Name);
            })
            .Select(id => AdminCategoryCounts.ToResponse(byId[id], tree.Depth(id), counts.GetValueOrDefault(id)))
            .ToList();
    }
}

/// <summary>
/// <c>GET /admin/products</c>: filters <c>q</c> (every name token or a SKU prefix), category subtree, status, on sale,
/// stock status; aggregates over all variants; order <c>updated_at desc, id</c>.
/// </summary>
internal sealed class AdminListProductsQueryHandler(ZebdaDbContext dbContext, TimeProvider timeProvider)
    : IQueryHandler<AdminListProductsQuery, PagedResponse<AdminProductListItem>>
{
    private const string SaleActive =
        "(v.sale_price IS NOT NULL AND (v.sale_starts_at IS NULL OR v.sale_starts_at <= @now) AND (v.sale_ends_at IS NULL OR @now < v.sale_ends_at))";

    public async Task<PagedResponse<AdminProductListItem>> HandleAsync(AdminListProductsQuery query, CancellationToken cancellationToken)
    {
        var from = new StringBuilder()
            .Append("FROM catalog.products p JOIN catalog.categories c ON c.id = p.category_id ")
            .Append("CROSS JOIN LATERAL (SELECT count(v.id)::int AS variant_count, min(v.price) AS min_price, max(v.price) AS max_price, ")
            .Append("coalesce(sum(v.stock_qty), 0)::bigint AS total_stock, ")
            .Append("max(CASE WHEN v.is_active THEN (CASE WHEN v.stock_qty <= 0 THEN 0 WHEN v.stock_qty <= v.low_stock_threshold THEN 1 ELSE 2 END) END) AS best_rank, ")
            .Append("coalesce(bool_or").Append(SaleActive).Append(", false) AS any_sale, ")
            .Append("coalesce(bool_or(v.is_active AND v.stock_qty > 0 AND v.stock_qty <= v.low_stock_threshold), false) AS any_low, ")
            .Append("coalesce(bool_or(v.is_active AND v.stock_qty <= 0), false) AS any_out ")
            .Append("FROM catalog.product_variants v WHERE v.product_id = p.id) agg WHERE TRUE");
        var parameters = new List<NpgsqlParameter> { new("now", NpgsqlDbType.TimestampTz) { Value = timeProvider.GetUtcNow() } };

        if (query.CategoryId is { } categoryId)
        {
            var snapshot = await CategorySnapshot.LoadAsync(dbContext, cancellationToken);
            from.Append(" AND p.category_id = ANY(@category_ids)");
            parameters.Add(new NpgsqlParameter("category_ids", NpgsqlDbType.Array | NpgsqlDbType.Uuid) { Value = snapshot.Tree.SubtreeOf(categoryId).ToArray() });
        }

        if (query.IsActive is { } isActive)
        {
            from.Append(" AND p.is_active = @is_active");
            parameters.Add(new NpgsqlParameter("is_active", isActive));
        }

        if (query.OnSale == true)
        {
            from.Append(" AND agg.any_sale");
        }

        if (query.StockFilter == StockStatus.LowStock)
        {
            from.Append(" AND agg.any_low");
        }
        else if (query.StockFilter == StockStatus.OutOfStock)
        {
            from.Append(" AND agg.any_out");
        }

        AppendText(from, parameters, query.Q);

        var total = (await RawSql.QueryAsync(dbContext, "SELECT count(*)::int " + from, Clone(parameters), r => r.GetInt32(0), cancellationToken))[0];
        if (Paging.OffsetOf(query.Page, query.PageSize, total) is not { } offset)
        {
            return new PagedResponse<AdminProductListItem>([], query.Page, query.PageSize, total);
        }

        var sql = "SELECT p.id, p.name, p.category_id, c.name, agg.variant_count, agg.min_price, agg.max_price, agg.total_stock, p.is_active, " +
            "agg.any_sale, agg.best_rank, p.updated_at, " +
            "(SELECT pi.image_id FROM catalog.product_images pi WHERE pi.product_id = p.id ORDER BY pi.sort_order, pi.image_id LIMIT 1) " +
            from + " ORDER BY p.updated_at DESC, p.id DESC LIMIT @limit OFFSET @offset";
        var pageParameters = Clone(parameters);
        pageParameters.Add(new NpgsqlParameter("limit", query.PageSize));
        pageParameters.Add(new NpgsqlParameter("offset", offset));
        var items = await RawSql.QueryAsync(dbContext, sql, pageParameters, Map, cancellationToken);

        return new PagedResponse<AdminProductListItem>(items, query.Page, query.PageSize, total);
    }

    private static void AppendText(StringBuilder from, List<NpgsqlParameter> parameters, string? q)
    {
        var tokens = ArabicText.Tokens(q);
        if (tokens.Count == 0)
        {
            return;
        }

        from.Append(" AND ((TRUE");
        for (var i = 0; i < tokens.Count; i++)
        {
            from.Append(" AND p.name_normalized LIKE @t").Append(i).Append(" ESCAPE '\\'");
            parameters.Add(new NpgsqlParameter("t" + i, NpgsqlDbType.Text) { Value = "%" + RawSql.EscapeLike(tokens[i]) + "%" });
        }

        from.Append(") OR EXISTS (SELECT 1 FROM catalog.product_variants sv WHERE sv.product_id = p.id AND sv.sku LIKE @sku ESCAPE '\\'))");
        parameters.Add(new NpgsqlParameter("sku", NpgsqlDbType.Text) { Value = RawSql.EscapeLike(q!.Trim().ToUpperInvariant()) + "%" });
    }

    private static List<NpgsqlParameter> Clone(List<NpgsqlParameter> parameters) => parameters.Select(p => p.Clone()).ToList();

    private static AdminProductListItem Map(DbDataReader reader)
    {
        var imageId = reader.GetNullable<Guid>(12);
        return new AdminProductListItem(
            reader.GetGuid(0),
            reader.GetString(1),
            reader.GetGuid(2),
            reader.GetString(3),
            CatalogImageUrls.For(imageId, ImageSize.Thumb),
            reader.GetInt32(4),
            reader.GetNullable<long>(5),
            reader.GetNullable<long>(6),
            reader.GetInt64(7),
            reader.GetBoolean(8),
            reader.GetBoolean(9),
            reader.GetNullable<int>(10) switch
            {
                null => null,
                2 => StockStatus.Available,
                1 => StockStatus.LowStock,
                _ => StockStatus.OutOfStock,
            },
            reader.GetFieldValue<DateTime>(11));
    }
}

/// <summary><c>GET /admin/variants/{id}/stock-movements</c>: newest first, admin names via the Identity contract.</summary>
internal sealed class ListStockMovementsQueryHandler(ZebdaDbContext dbContext, IAdminUserDirectory adminUsers)
    : IQueryHandler<ListStockMovementsQuery, Result<PagedResponse<StockMovementResponse>>>
{
    public async Task<Result<PagedResponse<StockMovementResponse>>> HandleAsync(ListStockMovementsQuery query, CancellationToken cancellationToken)
    {
        if (!await dbContext.ProductVariants.AnyAsync(v => v.Id == query.VariantId, cancellationToken))
        {
            return CatalogErrors.NotFound;
        }

        var movements = dbContext.StockMovements.AsNoTracking().Where(m => m.VariantId == query.VariantId);
        var total = await movements.CountAsync(cancellationToken);
        var page = Paging.OffsetOf(query.Page, query.PageSize, total) is not { } offset
            ? []
            : await movements
                .OrderByDescending(m => m.CreatedAt).ThenByDescending(m => m.Id)
                .Skip(offset)
                .Take(query.PageSize)
                .ToListAsync(cancellationToken);

        var adminIds = page.Where(m => m.AdminUserId is not null).Select(m => m.AdminUserId!.Value).Distinct().ToList();
        var admins = await adminUsers.GetByIdsAsync(adminIds, cancellationToken);
        var items = page
            .Select(m => m.ToResponse(m.AdminUserId is { } id && admins.TryGetValue(id, out var admin) ? admin.FullName : null))
            .ToList();
        return new PagedResponse<StockMovementResponse>(items, query.Page, query.PageSize, total);
    }
}

/// <summary>Single admin resources with their ETag version: <c>xmin</c> for categories/products, <c>version</c> for variants.</summary>
internal sealed class CatalogAdminReader(ZebdaDbContext dbContext, TimeProvider timeProvider) : ICatalogAdminReader
{
    public async Task<Versioned<AdminCategoryResponse>?> GetCategoryAsync(Guid id, CancellationToken cancellationToken)
    {
        var row = await dbContext.Categories.AsNoTracking()
            .Where(c => c.Id == id)
            .Select(c => new { Category = c, Version = EF.Property<uint>(c, RowVersion.PropertyName) })
            .FirstOrDefaultAsync(cancellationToken);
        if (row is null)
        {
            return null;
        }

        var tree = new CategoryTree((await dbContext.Categories.AsNoTracking().Select(c => new { c.Id, c.ParentId }).ToListAsync(cancellationToken))
            .Select(c => (c.Id, c.ParentId)));
        var counts = await AdminCategoryCounts.LoadAsync(dbContext, id, cancellationToken);
        return new Versioned<AdminCategoryResponse>(AdminCategoryCounts.ToResponse(row.Category, tree.Depth(id), counts.GetValueOrDefault(id)), row.Version);
    }

    public async Task<Versioned<AdminProductResponse>?> GetProductAsync(Guid id, CancellationToken cancellationToken)
    {
        var row = await dbContext.Products.AsNoTracking()
            .Include(p => p.Images)
            .Where(p => p.Id == id)
            .Select(p => new { Product = p, Version = EF.Property<uint>(p, RowVersion.PropertyName) })
            .FirstOrDefaultAsync(cancellationToken);
        if (row is null)
        {
            return null;
        }

        var product = row.Product;
        var categoryName = await dbContext.Categories.AsNoTracking().Where(c => c.Id == product.CategoryId).Select(c => c.Name).FirstAsync(cancellationToken);
        var variants = await dbContext.ProductVariants.AsNoTracking()
            .Where(v => v.ProductId == id)
            .OrderBy(v => v.SortOrder).ThenBy(v => v.Id)
            .ToListAsync(cancellationToken);
        var now = timeProvider.GetUtcNow();

        return new Versioned<AdminProductResponse>(
            new AdminProductResponse(
                product.Id,
                product.Name,
                product.Description,
                product.CategoryId,
                categoryName,
                product.IsActive,
                product.Images.Select(i => CatalogImageUrls.Set(i.ImageId)).ToList(),
                variants.Select(v => v.ToAdminResponse(now)).ToList(),
                product.CreatedAt.UtcDateTime,
                product.UpdatedAt.UtcDateTime),
            row.Version);
    }

    public async Task<Versioned<AdminVariantResponse>?> GetVariantAsync(Guid id, CancellationToken cancellationToken)
    {
        var variant = await dbContext.ProductVariants.AsNoTracking().FirstOrDefaultAsync(v => v.Id == id, cancellationToken);
        return variant is null ? null : new Versioned<AdminVariantResponse>(variant.ToAdminResponse(timeProvider.GetUtcNow()), (uint)variant.Version);
    }
}

internal static class AdminCategoryCounts
{
    /// <summary>Products directly in each category (any status); one category when <paramref name="categoryId"/> is set.</summary>
    public static async Task<Dictionary<Guid, int>> LoadAsync(ZebdaDbContext dbContext, Guid? categoryId, CancellationToken cancellationToken)
    {
        var products = dbContext.Products.AsNoTracking();
        if (categoryId is { } id)
        {
            products = products.Where(p => p.CategoryId == id);
        }

        return await products
            .GroupBy(p => p.CategoryId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.Key, g => g.Count, cancellationToken);
    }

    public static AdminCategoryResponse ToResponse(Category category, int depth, int productCount) =>
        new(
            category.Id,
            category.ParentId,
            category.Name,
            category.Slug,
            category.ImageId,
            CatalogImageUrls.For(category.ImageId, ImageSize.Thumb),
            category.SortOrder,
            depth,
            category.IsActive,
            productCount,
            category.CreatedAt.UtcDateTime,
            category.UpdatedAt.UtcDateTime);
}
