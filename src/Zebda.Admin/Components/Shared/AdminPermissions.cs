namespace Zebda.Admin.Components.Shared;

/// <summary>Permission keys the Admin UI checks (docs/09 §2; the API enforces the same).</summary>
public static class AdminPermissions
{
    public const string AdminsManage = "admins.manage";
    public const string AuditRead = "audit.read";
    public const string CatalogRead = "catalog.read";
    public const string CatalogWrite = "catalog.write";
    public const string CatalogPricing = "catalog.pricing";
    public const string CatalogStock = "catalog.stock";
    public const string MarketingRead = "marketing.read";
    public const string MarketingWrite = "marketing.write";
    public const string MarketingPublish = "marketing.publish";
    public const string OrdersRead = "orders.read";
    public const string OrdersStatus = "orders.status";
    public const string OrdersCancel = "orders.cancel";
    public const string CustomersRead = "customers.read";
    public const string CustomersPii = "customers.pii";
    public const string CustomersManage = "customers.manage";
    public const string RewardsAdjust = "rewards.adjust";
    public const string SettingsRead = "settings.read";
    public const string SettingsWrite = "settings.write";

    public const string AdminsManagePolicy = "perm:" + AdminsManage;
    public const string AuditReadPolicy = "perm:" + AuditRead;
    public const string CatalogReadPolicy = "perm:" + CatalogRead;
    public const string CatalogWritePolicy = "perm:" + CatalogWrite;
    public const string CatalogPricingPolicy = "perm:" + CatalogPricing;
    public const string CatalogStockPolicy = "perm:" + CatalogStock;
    public const string MarketingReadPolicy = "perm:" + MarketingRead;
    public const string MarketingWritePolicy = "perm:" + MarketingWrite;
    public const string OrdersReadPolicy = "perm:" + OrdersRead;
    public const string CustomersReadPolicy = "perm:" + CustomersRead;
    public const string SettingsReadPolicy = "perm:" + SettingsRead;
}
