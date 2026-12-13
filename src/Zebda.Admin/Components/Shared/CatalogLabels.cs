using MudBlazor;
using Zebda.ApiClient;

namespace Zebda.Admin.Components.Shared;

/// <summary>Arabic labels, colours and icons for catalogue enums (status is never shown by colour alone).</summary>
public static class CatalogLabels
{
    /// <summary>Reasons an admin may choose (the API accepts only these four).</summary>
    public static IReadOnlyList<StockMovementReason> AdminReasons { get; } =
        [StockMovementReason.Restock, StockMovementReason.Damaged, StockMovementReason.Correction, StockMovementReason.Other];

    public static string Stock(StockStatus? status) => status switch
    {
        StockStatus.Available => "متوفر",
        StockStatus.LowStock => "مخزون منخفض",
        StockStatus.OutOfStock => "غير متوفر",
        _ => "لا توجد عبوات",
    };

    public static Color StockColor(StockStatus? status) => status switch
    {
        StockStatus.Available => Color.Success,
        StockStatus.LowStock => Color.Warning,
        StockStatus.OutOfStock => Color.Error,
        _ => Color.Default,
    };

    public static string StockIcon(StockStatus? status) => status switch
    {
        StockStatus.Available => Icons.Material.Outlined.CheckCircle,
        StockStatus.LowStock => Icons.Material.Outlined.Warning,
        StockStatus.OutOfStock => Icons.Material.Outlined.RemoveShoppingCart,
        _ => Icons.Material.Outlined.HelpOutline,
    };

    public static string Reason(StockMovementReason reason) => reason switch
    {
        StockMovementReason.Restock => "توريد",
        StockMovementReason.Damaged => "تالف",
        StockMovementReason.Correction => "تصحيح جرد",
        StockMovementReason.Other => "أخرى",
        StockMovementReason.OrderPlaced => "طلب",
        StockMovementReason.OrderCancelled => "إلغاء طلب",
        StockMovementReason.OrderReturned => "مرتجع طلب",
        _ => "—",
    };
}
