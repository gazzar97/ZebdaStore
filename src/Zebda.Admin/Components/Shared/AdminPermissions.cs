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

    public const string AdminsManagePolicy = "perm:" + AdminsManage;
    public const string AuditReadPolicy = "perm:" + AuditRead;
    public const string CatalogReadPolicy = "perm:" + CatalogRead;
    public const string CatalogWritePolicy = "perm:" + CatalogWrite;
    public const string CatalogPricingPolicy = "perm:" + CatalogPricing;
    public const string CatalogStockPolicy = "perm:" + CatalogStock;
}
