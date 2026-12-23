namespace Zebda.Admin.Components.Shared;

/// <summary>Arabic labels for system role names and audit identifiers (the UI shows no English text).</summary>
public static class AdminLabels
{
    public const string SuperAdminRole = "SuperAdmin";

    private static readonly Dictionary<string, string> SystemRoles = new(StringComparer.Ordinal)
    {
        [SuperAdminRole] = "مدير النظام",
        ["CatalogManager"] = "مدير المنتجات",
        ["OrdersManager"] = "مدير الطلبات",
        ["MarketingManager"] = "مدير التسويق",
    };

    /// <summary>Audited entity types (docs/09 A15) with their Arabic labels.</summary>
    public static readonly IReadOnlyDictionary<string, string> EntityTypes = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["admin_user"] = "مستخدم",
        ["admin_role"] = "دور",
        ["admin_role_permission"] = "صلاحية دور",
        ["admin_user_role"] = "دور مستخدم",
        ["customer"] = "عميل",
        ["category"] = "قسم",
        ["product"] = "منتج",
        ["product_variant"] = "عبوة",
        ["product_image"] = "صورة منتج",
        ["catalog_image"] = "صورة",
        ["reward_adjustment"] = "تعديل رصيد",
        ["app_setting"] = "إعداد",
    };

    public static readonly IReadOnlyDictionary<string, string> Verbs = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["create"] = "إضافة",
        ["update"] = "تعديل",
        ["delete"] = "حذف",
    };

    private static readonly Dictionary<string, string> Fields = new(StringComparer.Ordinal)
    {
        ["id"] = "المعرّف",
        ["email"] = "البريد الإلكتروني",
        ["fullName"] = "الاسم",
        ["name"] = "الاسم",
        ["description"] = "الوصف",
        ["isActive"] = "نشط",
        ["isSystem"] = "دور نظام",
        ["mustChangePassword"] = "يجب تغيير كلمة المرور",
        ["failedLoginCount"] = "محاولات الدخول الخاطئة",
        ["lockoutUntil"] = "مقفل حتى",
        ["lastLoginAt"] = "آخر دخول",
        ["createdAt"] = "تاريخ الإنشاء",
        ["updatedAt"] = "آخر تعديل",
        ["permission"] = "الصلاحية",
        ["roleId"] = "الدور",
        ["adminUserId"] = "المستخدم",
        ["status"] = "الحالة",
        ["phoneE164"] = "رقم الهاتف",
        ["blockedReason"] = "سبب الإيقاف",
        ["parentId"] = "القسم الأب",
        ["slug"] = "المعرّف النصي",
        ["imageId"] = "الصورة",
        ["sortOrder"] = "الترتيب",
        ["categoryId"] = "القسم",
        ["nameNormalized"] = "الاسم للبحث",
        ["productId"] = "المنتج",
        ["sku"] = "رمز العبوة",
        ["price"] = "السعر",
        ["salePrice"] = "سعر العرض",
        ["saleStartsAt"] = "بداية العرض",
        ["saleEndsAt"] = "نهاية العرض",
        ["lowStockThreshold"] = "حد المخزون المنخفض",
        ["maxPerOrder"] = "الحد الأقصى للطلب",
        ["version"] = "الإصدار",
        ["sourceContentType"] = "نوع الملف",
        ["sourceByteLength"] = "حجم الملف",
        ["sha256"] = "بصمة الملف",
        ["originalWidth"] = "العرض",
        ["originalHeight"] = "الارتفاع",
        ["createdByAdminId"] = "رفعها",
        ["customerId"] = "العميل",
        ["amount"] = "المبلغ (بالقرش)",
        ["reason"] = "السبب",
        ["expiresAt"] = "ينتهي في",
    };

    public static string Role(string name) => SystemRoles.TryGetValue(name, out var label) ? label : name;

    public static bool IsSystemRoleName(string name) => SystemRoles.ContainsKey(name);

    public static string EntityType(string entityType) => EntityTypes.TryGetValue(entityType, out var label) ? label : entityType;

    /// <summary>"admin_user.update" → "تعديل مستخدم".</summary>
    public static string Action(string action)
    {
        var dot = action.LastIndexOf('.');
        if (dot <= 0)
        {
            return action;
        }

        var verb = Verbs.TryGetValue(action[(dot + 1)..], out var v) ? v : action[(dot + 1)..];
        return $"{verb} {EntityType(action[..dot])}";
    }

    public static IEnumerable<(string Action, string Label)> AllActions() =>
        EntityTypes.Keys.SelectMany(type => Verbs.Keys.Select(verb => $"{type}.{verb}")).Select(a => (a, Action(a)));

    public static string Field(string key) => Fields.TryGetValue(key, out var label) ? label : key;
}
