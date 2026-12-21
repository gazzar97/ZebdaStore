using MudBlazor;
using Zebda.ApiClient;

namespace Zebda.Admin.Components.Shared;

/// <summary>Arabic labels, chip colours and icons of customers (docs/09 A07; 13 §3.2 — always icon + text).</summary>
public static class CustomerLabels
{
    public const string BlockAction = "إيقاف الحساب";
    public const string UnblockAction = "إعادة التفعيل";
    public const string NoName = "بدون اسم";

    /// <summary>Every status in the order of 09 A07 (list filter).</summary>
    public static IReadOnlyList<CustomerStatus> AllStatuses { get; } =
        [CustomerStatus.Active, CustomerStatus.Blocked, CustomerStatus.PendingDeletion, CustomerStatus.Deleted];

    public static string Status(CustomerStatus status) => status switch
    {
        CustomerStatus.Active => "نشط",
        CustomerStatus.Blocked => "موقوف",
        CustomerStatus.PendingDeletion => "طلب حذف",
        _ => "محذوف",
    };

    /// <summary>Semantic roles of 09 A07: success, error, warning; <c>Deleted</c> neutral (<c>onSurfaceVariant</c> via the default chip).</summary>
    public static Color StatusColor(CustomerStatus status) => status switch
    {
        CustomerStatus.Active => Color.Success,
        CustomerStatus.Blocked => Color.Error,
        CustomerStatus.PendingDeletion => Color.Warning,
        _ => Color.Default,
    };

    public static string StatusIcon(CustomerStatus status) => status switch
    {
        CustomerStatus.Active => Icons.Material.Outlined.CheckCircle,
        CustomerStatus.Blocked => Icons.Material.Outlined.Block,
        CustomerStatus.PendingDeletion => Icons.Material.Outlined.Schedule,
        _ => Icons.Material.Outlined.PersonOff,
    };

    /// <summary>Block/unblock are offered only for <c>Active</c>/<c>Blocked</c>; never for <c>PendingDeletion</c>/<c>Deleted</c> (09 A07).</summary>
    public static bool CanBlock(CustomerStatus status) => status == CustomerStatus.Active;

    public static bool CanUnblock(CustomerStatus status) => status == CustomerStatus.Blocked;

    public static string Name(string? fullName) => string.IsNullOrWhiteSpace(fullName) ? NoName : fullName;

    public static string Channel(SignupChannel channel) => channel == SignupChannel.Web ? "الموقع" : "التطبيق";

    public static string Platform(DevicePlatform platform) => platform switch
    {
        DevicePlatform.Android => "أندرويد",
        DevicePlatform.IOS => "آي أو إس",
        _ => "ويب",
    };

    public static string PlatformIcon(DevicePlatform platform) => platform switch
    {
        DevicePlatform.Android => Icons.Material.Outlined.PhoneAndroid,
        DevicePlatform.IOS => Icons.Material.Outlined.PhoneIphone,
        _ => Icons.Material.Outlined.Language,
    };

    /// <summary>One line of the address members the API returned (masked addresses have only area fields).</summary>
    public static string AddressLine(AdminCustomerAddress address)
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
