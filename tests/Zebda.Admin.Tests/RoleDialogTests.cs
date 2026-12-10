using Bunit;
using MudBlazor;
using NSubstitute;
using Zebda.Admin.Components.Dialogs;
using Zebda.ApiClient;

namespace Zebda.Admin.Tests;

/// <summary>AC28: SuperAdmin is locked in the role editor.</summary>
public sealed class RoleDialogTests : ComponentTestBase
{
    private static readonly PermissionResponse[] Permissions =
    [
        new() { Key = "admins.manage", Group = "الإدارة", Description = "إدارة المستخدمين والأدوار" },
        new() { Key = "audit.read", Group = "الإدارة", Description = "عرض سجل العمليات" },
    ];

    private IRenderedComponent<ProvidersHost> OpenRole(RoleResponse role)
    {
        Api.ListPermissionsAsync(Arg.Any<CancellationToken>()).Returns(Permissions);
        Api.GetRoleAsync(role.Id, Arg.Any<CancellationToken>()).Returns(FakeApi.Versioned(role, "\"3\""));
        var host = RenderWithProviders<DialogOpener>();
        var dialogs = Services.GetService(typeof(IDialogService)) as IDialogService;
        var parameters = new DialogParameters<RoleDialog> { { d => d.Id, role.Id } };
        host.InvokeAsync(() => dialogs!.ShowAsync<RoleDialog>("تعديل دور", parameters));
        host.WaitForAssertion(() => host.FindAll(".role-dialog .permission-option").Count.ShouldBe(2));
        return host;
    }

    [Fact]
    public void SuperAdmin_NameAndPermissionsAreDisabled()
    {
        var host = OpenRole(new RoleResponse { Id = Guid.NewGuid(), Name = "SuperAdmin", IsSystem = true, Permissions = ["admins.manage", "audit.read"] });

        host.Find(".field-role-name input").HasAttribute("disabled").ShouldBeTrue();
        host.FindAll(".permission-option input").ShouldAllBe(i => i.HasAttribute("disabled"));
        TextOf(host).ShouldContain("صلاحيات مدير النظام ثابتة ولا يمكن تعديلها.");
    }

    [Fact]
    public void OtherSystemRole_NameDisabled_PermissionsEditable()
    {
        var host = OpenRole(new RoleResponse { Id = Guid.NewGuid(), Name = "Support", IsSystem = true, Permissions = ["audit.read"] });

        host.Find(".field-role-name input").HasAttribute("disabled").ShouldBeTrue();
        host.FindAll(".permission-option input").ShouldAllBe(i => !i.HasAttribute("disabled"));
    }

    [Fact]
    public void CustomRole_NameEditable()
    {
        var host = OpenRole(new RoleResponse { Id = Guid.NewGuid(), Name = "مراجع", IsSystem = false, Permissions = [] });

        host.Find(".field-role-name input").HasAttribute("disabled").ShouldBeFalse();
    }

    private sealed class DialogOpener : Microsoft.AspNetCore.Components.ComponentBase;
}
