namespace Zebda.Application.Identity.Contracts;

/// <summary>A permission with its Arabic UI group and description (docs/09 §2).</summary>
public sealed record PermissionInfo(string Key, string Group, string Description);

/// <summary>A system role seeded at start-up with its permission set (docs/09 §2 matrix).</summary>
public sealed record SeededRole(string Name, string Description, IReadOnlyList<string> Permissions);

/// <summary>The permission catalogue (docs/09 §2). Domain stores plain strings; the API and the seeder use these keys.</summary>
public static class Permissions
{
    public const string CatalogRead = "catalog.read";
    public const string CatalogWrite = "catalog.write";
    public const string CatalogPricing = "catalog.pricing";
    public const string CatalogStock = "catalog.stock";
    public const string OrdersRead = "orders.read";
    public const string OrdersStatus = "orders.status";
    public const string OrdersCancel = "orders.cancel";
    public const string CustomersRead = "customers.read";
    public const string CustomersPii = "customers.pii";
    public const string CustomersManage = "customers.manage";
    public const string RewardsAdjust = "rewards.adjust";
    public const string MarketingRead = "marketing.read";
    public const string MarketingWrite = "marketing.write";
    public const string MarketingPublish = "marketing.publish";
    public const string ReportsRead = "reports.read";
    public const string ReportsExport = "reports.export";
    public const string SettingsRead = "settings.read";
    public const string SettingsWrite = "settings.write";
    public const string AdminsManage = "admins.manage";
    public const string AuditRead = "audit.read";

    /// <summary>Catalogue in docs/09 §2 order.</summary>
    public static IReadOnlyList<PermissionInfo> Catalogue { get; } =
    [
        new(CatalogRead, "المنتجات", "عرض المنتجات والأقسام"),
        new(CatalogWrite, "المنتجات", "إضافة وتعديل المنتجات والأقسام والصور"),
        new(CatalogPricing, "المنتجات", "تعديل الأسعار وأسعار العروض"),
        new(CatalogStock, "المنتجات", "تعديل المخزون"),
        new(OrdersRead, "الطلبات", "عرض الطلبات"),
        new(OrdersStatus, "الطلبات", "تغيير حالة الطلب"),
        new(OrdersCancel, "الطلبات", "إلغاء وإرجاع الطلبات وتأكيد الاسترداد"),
        new(CustomersRead, "العملاء", "عرض العملاء"),
        new(CustomersPii, "العملاء", "عرض أرقام الهواتف والعناوين كاملة"),
        new(CustomersManage, "العملاء", "إيقاف وتفعيل العملاء"),
        new(RewardsAdjust, "المكافآت", "تعديل رصيد المكافآت يدوياً"),
        new(MarketingRead, "التسويق", "عرض الحملات والعروض والطلبات الجماعية"),
        new(MarketingWrite, "التسويق", "إضافة وتعديل الحملات والعروض وأكواد الخصم"),
        new(MarketingPublish, "التسويق", "تفعيل وإيقاف وإنهاء الحملات والعروض"),
        new(ReportsRead, "التقارير", "عرض لوحة التحكم والتقارير"),
        new(ReportsExport, "التقارير", "تصدير التقارير"),
        new(SettingsRead, "الإعدادات", "عرض الإعدادات"),
        new(SettingsWrite, "الإعدادات", "تعديل الإعدادات"),
        new(AdminsManage, "المستخدمون", "إدارة المستخدمين والأدوار"),
        new(AuditRead, "المستخدمون", "عرض سجل العمليات"),
    ];

    public static IReadOnlyList<string> AllKeys { get; } = Catalogue.Select(p => p.Key).ToArray();

    private static readonly Dictionary<string, int> Order =
        Catalogue.Select((p, i) => (p.Key, i)).ToDictionary(x => x.Key, x => x.i, StringComparer.Ordinal);

    public static bool IsKnown(string? key) => key is not null && Order.ContainsKey(key);

    /// <summary>Sorts permission keys in catalogue order (unknown keys last, ordinal).</summary>
    public static IReadOnlyList<string> InCatalogueOrder(IEnumerable<string> keys) =>
        keys.Distinct(StringComparer.Ordinal)
            .OrderBy(k => Order.TryGetValue(k, out var i) ? i : int.MaxValue)
            .ThenBy(k => k, StringComparer.Ordinal)
            .ToArray();

    public const string SuperAdminRole = "SuperAdmin";
    public const string CatalogManagerRole = "CatalogManager";
    public const string OrdersManagerRole = "OrdersManager";
    public const string MarketingManagerRole = "MarketingManager";

    /// <summary>The four system roles and their permission sets (docs/09 §2). <c>SuperAdmin</c> always holds the full catalogue.</summary>
    public static IReadOnlyList<SeededRole> SeededRoles { get; } =
    [
        new(SuperAdminRole, "مدير النظام — جميع الصلاحيات", AllKeys),
        new(
            CatalogManagerRole,
            "مدير المنتجات",
            [CatalogRead, CatalogWrite, CatalogPricing, CatalogStock, ReportsRead, SettingsRead]),
        new(
            OrdersManagerRole,
            "مدير الطلبات",
            [CatalogRead, CatalogStock, OrdersRead, OrdersStatus, OrdersCancel, CustomersRead, CustomersPii, CustomersManage, ReportsRead, SettingsRead]),
        new(
            MarketingManagerRole,
            "مدير التسويق",
            [CatalogRead, OrdersRead, CustomersRead, RewardsAdjust, MarketingRead, MarketingWrite, MarketingPublish, ReportsRead, ReportsExport, SettingsRead]),
    ];
}
