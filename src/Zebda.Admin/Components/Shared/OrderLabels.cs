using MudBlazor;
using Zebda.ApiClient;

namespace Zebda.Admin.Components.Shared;

/// <summary>Arabic labels, chip colours and icons of orders (docs/09 A05, A06, A11; 13 §3.2 — always icon + text).</summary>
public static class OrderLabels
{
    public const string CashOnDelivery = "الدفع عند الاستلام";
    public const string ToCollect = "المطلوب تحصيله عند الاستلام";
    public const string GroupBadge = "طلب جماعي";
    public const string SoundSwitch = "تنبيه صوتي للطلبات الجديدة";

    /// <summary>Every status in lifecycle order (filters).</summary>
    public static IReadOnlyList<OrderStatus> AllStatuses { get; } =
    [
        OrderStatus.Pending,
        OrderStatus.Confirmed,
        OrderStatus.Preparing,
        OrderStatus.OutForDelivery,
        OrderStatus.Delivered,
        OrderStatus.Cancelled,
        OrderStatus.Returned,
    ];

    public static string Status(OrderStatus status) => status switch
    {
        OrderStatus.Pending => "في انتظار التأكيد",
        OrderStatus.Confirmed => "تم التأكيد",
        OrderStatus.Preparing => "جاري التحضير",
        OrderStatus.OutForDelivery => "في الطريق",
        OrderStatus.Delivered => "تم التوصيل",
        OrderStatus.Cancelled => "ملغي",
        _ => "مرتجع",
    };

    public static Color StatusColor(OrderStatus status) => status switch
    {
        OrderStatus.Pending => Color.Warning,
        OrderStatus.Delivered => Color.Success,
        OrderStatus.Cancelled or OrderStatus.Returned => Color.Error,
        _ => Color.Info,
    };

    public static string StatusIcon(OrderStatus status) => status switch
    {
        OrderStatus.Pending => Icons.Material.Outlined.Schedule,
        OrderStatus.Confirmed => Icons.Material.Outlined.CheckCircleOutline,
        OrderStatus.Preparing => Icons.Material.Outlined.Inventory2,
        OrderStatus.OutForDelivery => Icons.Material.Outlined.LocalShipping,
        OrderStatus.Delivered => Icons.Material.Filled.CheckCircle,
        OrderStatus.Cancelled => Icons.Material.Outlined.Cancel,
        _ => Icons.Material.Outlined.AssignmentReturn,
    };

    /// <summary>The A06 button of a forward status.</summary>
    public static string Action(OrderStatus status) => status switch
    {
        OrderStatus.Confirmed => "تأكيد الطلب",
        OrderStatus.Preparing => "بدء التحضير",
        OrderStatus.OutForDelivery => "خرج للتوصيل",
        OrderStatus.Delivered => "تم التوصيل",
        _ => Status(status),
    };

    public const string CancelAction = "إلغاء الطلب";
    public const string ReturnAction = "تسجيل مرتجع";

    public static string Actor(OrderActorType actor) => actor switch
    {
        OrderActorType.Customer => "العميل",
        OrderActorType.Admin => "الإدارة",
        _ => "النظام",
    };

    public static string DiscountSource(OrderDiscountSource source) => source switch
    {
        OrderDiscountSource.Promotion => "عرض",
        OrderDiscountSource.PromoCode => "كود خصم",
        OrderDiscountSource.GroupReward => "مكافأة الطلب الجماعي",
        _ => "رصيد المكافآت",
    };

    public static string Redemption(PromoCodeRedemptionStatus status) => status == PromoCodeRedemptionStatus.Applied ? "مطبّق" : "ملغي";

    public static Color RedemptionColor(PromoCodeRedemptionStatus status) => status == PromoCodeRedemptionStatus.Applied ? Color.Success : Color.Default;

    public static string RedemptionIcon(PromoCodeRedemptionStatus status) =>
        status == PromoCodeRedemptionStatus.Applied ? Icons.Material.Outlined.CheckCircle : Icons.Material.Outlined.Undo;

    /// <summary>
    /// A phone the API returned unmasked (E.164 <c>+20…</c> digits only) — the call and WhatsApp links are shown only
    /// then (09 A06); masked phones (<c>+20 100 ••• 4567</c>) and tombstones never get links.
    /// </summary>
    public static bool IsUnmaskedPhone(string? phone) =>
        phone is { Length: > 3 } p && p.StartsWith("+20", StringComparison.Ordinal) && p.Skip(1).All(char.IsAsciiDigit);

    public static string TelLink(string phone) => "tel:" + phone;

    /// <summary><c>+201001234567</c> → <c>https://wa.me/201001234567</c>.</summary>
    public static string WhatsAppLink(string phone) => "https://wa.me/" + phone.TrimStart('+');

    /// <summary>One line: area, street, building, floor, apartment, landmark (the members the API returned).</summary>
    public static string AddressLine(AdminOrderAddress address)
    {
        ArgumentNullException.ThrowIfNull(address);

        var parts = new List<string> { address.Governorate, address.CityArea };
        AddPart(parts, address.Street, null);
        AddPart(parts, address.Building, "عمارة");
        AddPart(parts, address.Floor, "الدور");
        AddPart(parts, address.Apartment, "شقة");
        AddPart(parts, address.Landmark, "علامة مميزة:");
        return string.Join("، ", parts);
    }

    private static void AddPart(List<string> parts, string? value, string? prefix)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            parts.Add(prefix is null ? value : $"{prefix} {value}");
        }
    }
}
