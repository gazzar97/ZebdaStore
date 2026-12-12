using Zebda.Domain.Catalog;

namespace Zebda.Application.Catalog.Admin;

/// <summary>Entity → admin DTO mapping (UTC <see cref="DateTime"/>s on the wire).</summary>
public static class CatalogMappings
{
    public static AdminVariantResponse ToAdminResponse(this ProductVariant variant, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(variant);

        return new AdminVariantResponse(
            variant.Id,
            variant.ProductId,
            variant.Name,
            variant.Sku,
            variant.Price,
            variant.SalePrice,
            variant.SaleStartsAt?.UtcDateTime,
            variant.SaleEndsAt?.UtcDateTime,
            variant.IsSaleActive(now),
            variant.StockQty,
            variant.LowStockThreshold,
            variant.StockStatus,
            variant.MaxPerOrder,
            variant.SortOrder,
            variant.IsActive,
            variant.CreatedAt.UtcDateTime,
            variant.UpdatedAt.UtcDateTime);
    }

    public static StockMovementResponse ToResponse(this StockMovement movement, string? adminFullName)
    {
        ArgumentNullException.ThrowIfNull(movement);

        return new StockMovementResponse(
            movement.Id,
            movement.Delta,
            movement.Reason,
            movement.Note,
            movement.StockAfter,
            movement.ReferenceId,
            movement.AdminUserId,
            adminFullName,
            movement.CreatedAt.UtcDateTime);
    }
}
