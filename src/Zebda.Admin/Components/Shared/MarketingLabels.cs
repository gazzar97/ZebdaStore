using MudBlazor;
using Zebda.ApiClient;

namespace Zebda.Admin.Components.Shared;

/// <summary>Arabic labels, chip colours and icons of promotions and promo codes (docs/09 A10, A11).</summary>
public static class MarketingLabels
{
    public const string Live = "يعمل الآن";
    public const string EndConfirmation = "إنهاء العنصر لا يمكن التراجع عنه. هل تريد المتابعة؟";

    public static string Status(MarketingStatus status) => status switch
    {
        MarketingStatus.Draft => "مسودة",
        MarketingStatus.Active => "نشط",
        MarketingStatus.Paused => "موقوف",
        _ => "منتهي",
    };

    public static Color StatusColor(MarketingStatus status) => status switch
    {
        MarketingStatus.Active => Color.Success,
        MarketingStatus.Paused => Color.Warning,
        MarketingStatus.Draft => Color.Info,
        _ => Color.Default,
    };

    public static string StatusIcon(MarketingStatus status) => status switch
    {
        MarketingStatus.Draft => Icons.Material.Outlined.EditNote,
        MarketingStatus.Active => Icons.Material.Outlined.CheckCircle,
        MarketingStatus.Paused => Icons.Material.Outlined.PauseCircle,
        _ => Icons.Material.Outlined.Block,
    };

    public static string Scope(PromotionScope scope) => scope switch
    {
        PromotionScope.Cart => "السلة كاملة",
        PromotionScope.Category => "أقسام",
        _ => "منتجات",
    };

    public static string DiscountTypeLabel(DiscountType type) => type == DiscountType.Percent ? "نسبة" : "مبلغ ثابت";

    /// <summary><c>Percent</c> → <c>10%</c>; <c>Fixed</c> → <c>25.00 ج.م</c>.</summary>
    public static string Value(DiscountType type, long value) =>
        type == DiscountType.Percent ? PercentFormat.Format(value) : MoneyFormat.Format(value);

    /// <summary>Start → end in Cairo time; «بدون نهاية» when open-ended.</summary>
    public static string Window(DateTimeOffset startsAt, DateTimeOffset? endsAt) =>
        $"{AdminFormat.CairoDateTime(startsAt)} ← {(endsAt is null ? "بدون نهاية" : AdminFormat.CairoDateTime(endsAt))}";

    public static string YesNo(bool value) => value ? "نعم" : "لا";
}

/// <summary>Lifecycle actions of promotions and promo codes (06 §3.5).</summary>
public enum MarketingLifecycleAction
{
    Activate,
    Pause,
    End,
}
