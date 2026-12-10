using System.Net;
using Bunit;
using Microsoft.AspNetCore.Components;
using Zebda.Admin.Components.Layout;
using Zebda.Admin.Components.Shared;

namespace Zebda.Admin.Tests;

/// <summary>AC28: navigation entries follow the admin's permissions.</summary>
public sealed class MainLayoutTests : ComponentTestBase
{
    private string RenderLayout(params string[] policies)
    {
        var auth = AddAuthorization();
        auth.SetAuthorized("مدير التجربة");
        auth.SetPolicies(policies);
        var layout = Render<MainLayout>(p => p.Add(l => l.Body, (RenderFragment)(b => b.AddContent(0, "content"))));
        return WebUtility.HtmlDecode(layout.Markup);
    }

    [Fact]
    public void AdminsManage_ShowsUsersAndRoles_ButNotAudit()
    {
        var markup = RenderLayout(AdminPermissions.AdminsManagePolicy);

        markup.ShouldContain("المستخدمون والصلاحيات");
        markup.ShouldNotContain("سجل العمليات");
        markup.ShouldContain("تسجيل الخروج");
    }

    [Fact]
    public void AuditRead_ShowsAudit_ButNotUsers()
    {
        var markup = RenderLayout(AdminPermissions.AuditReadPolicy);

        markup.ShouldContain("سجل العمليات");
        markup.ShouldNotContain("المستخدمون والصلاحيات");
    }

    [Fact]
    public void NoPermissions_ShowsOnlyHome()
    {
        var markup = RenderLayout();

        markup.ShouldContain("الرئيسية");
        markup.ShouldNotContain("سجل العمليات");
        markup.ShouldNotContain("المستخدمون والصلاحيات");
    }
}
