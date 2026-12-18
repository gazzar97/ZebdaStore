using System.Net;
using Bunit;
using Microsoft.AspNetCore.Components;
using MudBlazor;
using MudBlazor.Utilities;
using Zebda.Admin.Components.Layout;
using Zebda.Admin.Components.Shared;
using Zebda.Ui;

namespace Zebda.Admin.Tests;

/// <summary>AC28: navigation entries follow the admin's permissions. DS A9: flat app bar and drawer on token surfaces.</summary>
public sealed class MainLayoutTests : ComponentTestBase
{
    private IRenderedComponent<MainLayout> RenderLayoutComponent(params string[] policies)
    {
        var auth = AddAuthorization();
        auth.SetAuthorized("مدير التجربة");
        auth.SetPolicies(policies);
        return Render<MainLayout>(p => p.Add(l => l.Body, (RenderFragment)(b => b.AddContent(0, "content"))));
    }

    private string RenderLayout(params string[] policies) => WebUtility.HtmlDecode(RenderLayoutComponent(policies).Markup);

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

    [Fact]
    public void AppBarAndDrawer_AreFlat_OnTokenSurfaces_WithTheBrandInPrimary()
    {
        var layout = RenderLayoutComponent();

        var appBar = layout.FindComponent<MudAppBar>();
        var drawer = layout.FindComponent<MudDrawer>();
        appBar.Instance.Elevation.ShouldBe(0);
        drawer.Instance.Elevation.ShouldBe(0);
        appBar.Find(".mud-appbar").ClassList.ShouldContain("mud-elevation-0");
        drawer.Find(".mud-drawer").ClassList.ShouldContain("mud-elevation-0");

        var theme = layout.FindComponent<MudThemeProvider>().Instance.Theme!;
        theme.ShouldBeSameAs(AdminTheme.Theme);
        theme.PaletteLight.AppbarBackground.ShouldBe(new MudColor(ZebdaTokens.Colors.Surface));
        theme.PaletteLight.AppbarText.ShouldBe(new MudColor(ZebdaTokens.Colors.OnSurface));
        theme.PaletteLight.DrawerBackground.ShouldBe(new MudColor(ZebdaTokens.Colors.SurfaceContainerLow));

        var brand = layout.FindComponents<MudText>().Single(t => t.Instance.Class?.Contains("brand-title", StringComparison.Ordinal) == true);
        brand.Instance.Color.ShouldBe(Color.Primary);
        WebUtility.HtmlDecode(brand.Markup).ShouldContain("زبدة الهانم");
    }
}

/// <summary>AC 25: catalogue navigation needs <c>catalog.read</c>.</summary>
public sealed class CatalogNavigationTests : ComponentTestBase
{
    private string RenderLayout(params string[] policies)
    {
        var auth = AddAuthorization();
        auth.SetAuthorized("مدير التجربة");
        auth.SetPolicies(policies);
        return WebUtility.HtmlDecode(Render<MainLayout>(p => p.Add(l => l.Body, (RenderFragment)(b => b.AddContent(0, "content")))).Markup);
    }

    [Fact]
    public void CatalogRead_ShowsProductsAndCategories()
    {
        var markup = RenderLayout(AdminPermissions.CatalogReadPolicy);

        markup.ShouldContain("المنتجات");
        markup.ShouldContain("الأقسام");
        markup.ShouldContain("nav-products");
        markup.ShouldContain("nav-categories");
    }

    [Fact]
    public void WithoutCatalogRead_HidesThem()
    {
        var markup = RenderLayout(AdminPermissions.AuditReadPolicy);

        markup.ShouldNotContain("nav-products");
        markup.ShouldNotContain("nav-categories");
    }
}
