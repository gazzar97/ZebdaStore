using System.Data.Common;
using System.Text;
using Npgsql;
using NpgsqlTypes;
using Zebda.Application.Catalog;
using Zebda.Application.Catalog.Browse;
using Zebda.Application.Pricing.Contracts;
using Zebda.Domain.Catalog;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Catalog.Queries;

/// <summary>Filter of the public card query; <see cref="CategoryIds"/> are already visible ids.</summary>
internal sealed record ProductCardFilter(Guid[] CategoryIds, IReadOnlyList<string> Tokens, bool OnSale, ProductSort Sort);

/// <summary>
/// Public product cards in SQL (docs/06 §2.3): visible products only; the card variant (cheapest in-stock active
/// variant by sale-aware price, all-out-of-stock fallback, ties → sort order, id) is picked in a <c>LATERAL</c>
/// subquery so price sorting and paging happen in the database. "Now" is a parameter (TimeProvider).
/// </summary>
internal static class ProductCardQuery
{
    private const string SaleActive =
        "(v.sale_price IS NOT NULL AND (v.sale_starts_at IS NULL OR v.sale_starts_at <= @now) AND (v.sale_ends_at IS NULL OR @now < v.sale_ends_at))";

    private const string StatusRank =
        "(CASE WHEN v.stock_qty <= 0 THEN 0 WHEN v.stock_qty <= v.low_stock_threshold THEN 1 ELSE 2 END)";

    public static async Task<(IReadOnlyList<ProductCard> Items, int Total)> QueryAsync(
        ZebdaDbContext dbContext,
        ProductCardFilter filter,
        CategorySnapshot snapshot,
        IPromotionBadgeProvider badges,
        DateTimeOffset now,
        int page,
        int pageSize,
        bool countTotal,
        CancellationToken cancellationToken)
    {
        if (filter.CategoryIds.Length == 0)
        {
            return ([], 0);
        }

        var (from, parameters) = BuildFrom(filter, now);
        var total = 0;
        if (countTotal)
        {
            var counted = await RawSql.QueryAsync(dbContext, "SELECT count(*)::int " + from, parameters(), r => r.GetInt32(0), cancellationToken);
            total = counted[0];
            if (total == 0)
            {
                return ([], 0);
            }
        }

        var sql = new StringBuilder()
            .Append("SELECT p.id, p.name, cv.price, cv.sale_price, agg.active_count, agg.best_rank, ")
            .Append("(SELECT pi.image_id FROM catalog.product_images pi WHERE pi.product_id = p.id ORDER BY pi.sort_order, pi.image_id LIMIT 1) AS image_id, p.category_id ")
            .Append(from)
            .Append(" ORDER BY ").Append(OrderBy(filter))
            .Append(" LIMIT @limit OFFSET @offset")
            .ToString();
        var pageParameters = parameters();
        pageParameters.Add(new NpgsqlParameter("limit", pageSize));
        pageParameters.Add(new NpgsqlParameter("offset", (page - 1) * pageSize));

        var rows = await RawSql.QueryAsync(dbContext, sql, pageParameters, Map, cancellationToken);
        var items = await CardBadges.ApplyAsync(rows, snapshot, badges, now, cancellationToken);
        return (items, countTotal ? total : items.Count);
    }

    private static (string From, Func<List<NpgsqlParameter>> Parameters) BuildFrom(ProductCardFilter filter, DateTimeOffset now)
    {
        var sql = new StringBuilder()
            .Append("FROM catalog.products p ")
            .Append("CROSS JOIN LATERAL (SELECT count(*)::int AS active_count, max").Append(StatusRank).Append(" AS best_rank, ")
            .Append("coalesce(bool_or").Append(SaleActive).Append(", false) AS any_sale ")
            .Append("FROM catalog.product_variants v WHERE v.product_id = p.id AND v.is_active) agg ")
            .Append("CROSS JOIN LATERAL (SELECT v.price, CASE WHEN ").Append(SaleActive).Append(" THEN v.sale_price END AS sale_price, ")
            .Append("CASE WHEN ").Append(SaleActive).Append(" THEN v.sale_price ELSE v.price END AS effective_price ")
            .Append("FROM catalog.product_variants v WHERE v.product_id = p.id AND v.is_active ")
            .Append("ORDER BY (v.stock_qty <= 0), effective_price, v.sort_order, v.id LIMIT 1) cv ")
            .Append("WHERE p.is_active AND p.category_id = ANY(@category_ids)");

        if (filter.OnSale)
        {
            sql.Append(" AND agg.any_sale");
        }

        for (var i = 0; i < filter.Tokens.Count; i++)
        {
            sql.Append(" AND p.name_normalized LIKE @t").Append(i).Append(" ESCAPE '\\'");
        }

        return (sql.ToString(), Parameters);

        List<NpgsqlParameter> Parameters()
        {
            var list = new List<NpgsqlParameter>
            {
                new("now", NpgsqlDbType.TimestampTz) { Value = now },
                new("category_ids", NpgsqlDbType.Array | NpgsqlDbType.Uuid) { Value = filter.CategoryIds },
            };
            if (UsesRelevance(filter))
            {
                list.Add(new NpgsqlParameter("q", NpgsqlDbType.Text) { Value = string.Join(' ', filter.Tokens) });
            }

            for (var i = 0; i < filter.Tokens.Count; i++)
            {
                list.Add(new NpgsqlParameter("t" + i, NpgsqlDbType.Text) { Value = "%" + RawSql.EscapeLike(filter.Tokens[i]) + "%" });
            }

            return list;
        }
    }

    /// <summary>Every sort ends with <c>created_at desc, id desc</c> so paging is stable.</summary>
    private static string OrderBy(ProductCardFilter filter) => filter.Sort switch
    {
        ProductSort.Relevance when UsesRelevance(filter) => "word_similarity(@q, p.name_normalized) DESC, p.created_at DESC, p.id DESC",
        ProductSort.PriceAsc => "cv.effective_price ASC, p.created_at DESC, p.id DESC",
        ProductSort.PriceDesc => "cv.effective_price DESC, p.created_at DESC, p.id DESC",
        _ => "p.created_at DESC, p.id DESC",
    };

    private static bool UsesRelevance(ProductCardFilter filter) => filter.Sort == ProductSort.Relevance && filter.Tokens.Count > 0;

    private static (ProductCard Card, Guid CategoryId) Map(DbDataReader reader)
    {
        var rank = reader.GetInt32(5);
        var card = new ProductCard(
            reader.GetGuid(0),
            reader.GetString(1),
            CatalogImageUrls.For(reader.GetNullable<Guid>(6), ImageSize.Medium),
            reader.GetInt64(2),
            reader.GetNullable<long>(3),
            reader.GetInt32(4) > 1,
            rank switch
            {
                2 => StockStatus.Available,
                1 => StockStatus.LowStock,
                _ => StockStatus.OutOfStock,
            },
            []);
        return (card, reader.GetGuid(7));
    }
}
