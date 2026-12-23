using Microsoft.EntityFrameworkCore;
using Npgsql;
using NpgsqlTypes;
using Zebda.Application.Abstractions;
using Zebda.Application.Catalog.Abstractions;
using Zebda.Domain.Catalog;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Catalog.Persistence;

internal sealed class CategoryRepository(ZebdaDbContext dbContext) : ICategoryRepository
{
    public void Add(Category category) => dbContext.Categories.Add(category);

    public Task<Category?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.Categories.FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

    public async Task<IReadOnlyList<CategoryNode>> GetTreeNodesAsync(CancellationToken cancellationToken) =>
        await dbContext.Categories.AsNoTracking().Select(c => new CategoryNode(c.Id, c.ParentId)).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Category>> GetChildrenAsync(Guid? parentId, CancellationToken cancellationToken) =>
        await dbContext.Categories.Where(c => c.ParentId == parentId).ToListAsync(cancellationToken);

    public Task<bool> SiblingNameExistsAsync(Guid? parentId, string name, Guid? exceptId, CancellationToken cancellationToken)
    {
        var key = Category.NameKey(name);
        return dbContext.Categories.AnyAsync(
            c => c.ParentId == parentId && c.Name.ToLower() == key && (exceptId == null || c.Id != exceptId),
            cancellationToken);
    }

    public Task<bool> SlugExistsAsync(string slug, Guid? exceptId, CancellationToken cancellationToken) =>
        dbContext.Categories.AnyAsync(c => c.Slug == slug && (exceptId == null || c.Id != exceptId), cancellationToken);

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.Categories.AnyAsync(c => c.Id == id, cancellationToken);

    public async Task<int> NextSortOrderAsync(Guid? parentId, CancellationToken cancellationToken) =>
        (await dbContext.Categories.Where(c => c.ParentId == parentId).MaxAsync(c => (int?)c.SortOrder, cancellationToken) ?? -1) + 1;

    public void SetExpectedVersion(Category category, uint version)
    {
        var entry = dbContext.Entry(category);
        entry.Property(RowVersion.PropertyName).OriginalValue = version;
        entry.Property(c => c.UpdatedAt).IsModified = true;
    }
}

internal sealed class ProductRepository(ZebdaDbContext dbContext) : IProductRepository
{
    public void Add(Product product) => dbContext.Products.Add(product);

    public Task<Product?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.Products.Include(p => p.Images).FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.Products.AnyAsync(p => p.Id == id, cancellationToken);

    public Task<bool> HasActiveVariantAsync(Guid productId, CancellationToken cancellationToken) =>
        dbContext.ProductVariants.AnyAsync(v => v.ProductId == productId && v.IsActive, cancellationToken);

    public void SetExpectedVersion(Product product, uint version)
    {
        var entry = dbContext.Entry(product);
        entry.Property(RowVersion.PropertyName).OriginalValue = version;
        entry.Property(p => p.UpdatedAt).IsModified = true;
    }
}

internal sealed class ProductVariantRepository(ZebdaDbContext dbContext) : IProductVariantRepository
{
    public void Add(ProductVariant variant) => dbContext.ProductVariants.Add(variant);

    public Task<ProductVariant?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.ProductVariants.FirstOrDefaultAsync(v => v.Id == id, cancellationToken);

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.ProductVariants.AnyAsync(v => v.Id == id, cancellationToken);

    public Task<bool> SkuExistsAsync(string normalizedSku, Guid? exceptId, CancellationToken cancellationToken) =>
        dbContext.ProductVariants.AnyAsync(v => v.Sku == normalizedSku && (exceptId == null || v.Id != exceptId), cancellationToken);

    public async Task<int> NextSortOrderAsync(Guid productId, CancellationToken cancellationToken) =>
        (await dbContext.ProductVariants.Where(v => v.ProductId == productId).MaxAsync(v => (int?)v.SortOrder, cancellationToken) ?? -1) + 1;

    public void SetExpectedVersion(ProductVariant variant, int version) =>
        dbContext.Entry(variant).Property(v => v.Version).OriginalValue = version;
}

/// <summary>One advisory lock for every category-tree write (create, move, reorder).</summary>
internal sealed class CategoryTreeLock(ZebdaDbContext dbContext) : ICategoryTreeLock
{
    public const string Name = "catalog:category-tree";

    public Task LockAsync(CancellationToken cancellationToken) => AdvisoryLockKeys.AcquireAsync(dbContext, Name, cancellationToken);
}

/// <summary>
/// docs/05 §4 rule 1: <c>UPDATE … SET stock_qty = stock_qty + @delta WHERE … AND stock_qty + @delta &gt;= 0 RETURNING
/// stock_qty</c> and one movement row, both in the caller's transaction. Admin adjustments also check the 100 000 000
/// ceiling (05 §3.2). A duplicate order movement (<c>ux_stock_movements_order_variant_reason</c>) is reported as a
/// <see cref="ConstraintViolationException"/> so the outbox restore handlers can detect "already restored".
/// </summary>
internal sealed class StockLedger(ZebdaDbContext dbContext, TimeProvider timeProvider) : IStockLedger
{
    private const string LockSql = "SELECT stock_qty FROM catalog.product_variants WHERE id = @id FOR NO KEY UPDATE";

    private const string UpdateSql =
        """
        UPDATE catalog.product_variants SET stock_qty = stock_qty + @delta
        WHERE id = @id AND stock_qty + @delta >= 0
        RETURNING stock_qty
        """;

    private const string AdjustSql =
        """
        UPDATE catalog.product_variants SET stock_qty = stock_qty + @delta
        WHERE id = @id AND stock_qty + @delta >= 0 AND stock_qty + @delta <= @max
        RETURNING stock_qty
        """;

    private const string InsertSql =
        """
        INSERT INTO catalog.stock_movements (id, variant_id, delta, reason, note, reference_id, admin_user_id, stock_after, created_at, idempotency_key)
        VALUES (@id, @variant_id, @delta, @reason, @note, @reference_id, @admin_user_id, @stock_after, @created_at, @idempotency_key)
        """;

    public async Task<int?> LockAsync(Guid variantId, CancellationToken cancellationToken)
    {
        RequireTransaction();
        var stock = await RawSql.QueryAsync(dbContext, LockSql, [new NpgsqlParameter("id", variantId)], reader => reader.GetInt32(0), cancellationToken);
        return stock.Count == 0 ? null : stock[0];
    }

    public Task<StockMovement?> FindByKeyAsync(Guid idempotencyKey, CancellationToken cancellationToken) =>
        dbContext.StockMovements.AsNoTracking().SingleOrDefaultAsync(m => m.IdempotencyKey == idempotencyKey, cancellationToken);

    public Task<StockMovement?> TryApplyAsync(
        Guid variantId,
        int delta,
        StockMovementReason reason,
        string? note,
        Guid? referenceId,
        Guid? adminUserId,
        CancellationToken cancellationToken) =>
        ApplyAsync(UpdateSql, variantId, delta, reason, note, referenceId, adminUserId, idempotencyKey: null, cancellationToken);

    public Task<StockMovement?> TryAdjustAsync(
        Guid variantId,
        int delta,
        StockMovementReason reason,
        string? note,
        Guid? adminUserId,
        Guid idempotencyKey,
        CancellationToken cancellationToken) =>
        ApplyAsync(AdjustSql, variantId, delta, reason, note, referenceId: null, adminUserId, idempotencyKey, cancellationToken);

    private async Task<StockMovement?> ApplyAsync(
        string updateSql,
        Guid variantId,
        int delta,
        StockMovementReason reason,
        string? note,
        Guid? referenceId,
        Guid? adminUserId,
        Guid? idempotencyKey,
        CancellationToken cancellationToken)
    {
        RequireTransaction();
        var stock = await RawSql.QueryAsync(
            dbContext,
            updateSql,
            updateSql == AdjustSql
                ? [new NpgsqlParameter("delta", delta), new NpgsqlParameter("id", variantId), new NpgsqlParameter("max", StockAdjustmentRules.MaxStock)]
                : [new NpgsqlParameter("delta", delta), new NpgsqlParameter("id", variantId)],
            reader => reader.GetInt32(0),
            cancellationToken);
        if (stock.Count == 0)
        {
            return null;
        }

        var movement = StockMovement.Create(variantId, delta, reason, note, referenceId, adminUserId, stock[0], timeProvider.GetUtcNow(), idempotencyKey);
        int inserted;
        try
        {
            inserted = await RawSql.ExecuteAsync(
                dbContext,
                InsertSql,
                [
                    new NpgsqlParameter("id", movement.Id),
                    new NpgsqlParameter("variant_id", movement.VariantId),
                    new NpgsqlParameter("delta", movement.Delta),
                    new NpgsqlParameter("reason", movement.Reason.ToString()),
                    new NpgsqlParameter("note", NpgsqlDbType.Text) { Value = (object?)movement.Note ?? DBNull.Value },
                    new NpgsqlParameter("reference_id", NpgsqlDbType.Uuid) { Value = (object?)movement.ReferenceId ?? DBNull.Value },
                    new NpgsqlParameter("admin_user_id", NpgsqlDbType.Uuid) { Value = (object?)movement.AdminUserId ?? DBNull.Value },
                    new NpgsqlParameter("stock_after", movement.StockAfter),
                    new NpgsqlParameter("created_at", movement.CreatedAt),
                    new NpgsqlParameter("idempotency_key", NpgsqlDbType.Uuid) { Value = (object?)movement.IdempotencyKey ?? DBNull.Value },
                ],
                cancellationToken);
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            throw new ConstraintViolationException(ConstraintViolationKind.Unique, ex.ConstraintName, ex);
        }

        return inserted == 1 ? movement : throw new InvalidOperationException("The stock movement was not recorded.");
    }

    private void RequireTransaction()
    {
        if (dbContext.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Stock changes must run inside a transaction (update + movement).");
        }
    }
}
