namespace Zebda.Admin.Components.Shared;

/// <summary>Permission keys the Admin UI checks (docs/09 §2; the API enforces the same).</summary>
public static class AdminPermissions
{
    public const string AdminsManage = "admins.manage";
    public const string AuditRead = "audit.read";

    public const string AdminsManagePolicy = "perm:" + AdminsManage;
    public const string AuditReadPolicy = "perm:" + AuditRead;
}
