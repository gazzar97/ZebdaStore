using Bunit;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Zebda.Admin.Components.Pages;
using Zebda.ApiClient;

namespace Zebda.Admin.Tests;

/// <summary>AC28: admin users page, one-time temporary password, 412 handling.</summary>
public sealed class AdminUsersPageTests : ComponentTestBase
{
    private static readonly RoleResponse SupportRole = new() { Id = Guid.NewGuid(), Name = "Support", IsSystem = true, Permissions = ["customers.read"] };

    private static AdminUserResponse User(string name) => new()
    {
        Id = Guid.NewGuid(),
        Email = "user@zebda.test",
        FullName = name,
        IsActive = true,
        Roles = [new AdminRoleRef { Id = SupportRole.Id, Name = SupportRole.Name }],
        CreatedAt = DateTimeOffset.UtcNow,
    };

    private void GivenUsers(params AdminUserResponse[] users)
    {
        Api.ListAdminUsersAsync(Arg.Any<string?>(), Arg.Any<bool?>(), Arg.Any<int?>(), Arg.Any<int?>(), Arg.Any<CancellationToken>())
            .Returns(new PagedResponseOfAdminUserResponse { Items = users, Page = 1, PageSize = 20, TotalCount = users.Length });
        Api.ListRolesAsync(Arg.Any<CancellationToken>()).Returns([SupportRole]);
    }

    [Fact]
    public void RendersUserRows_WithArabicRoleNames()
    {
        GivenUsers(User("سارة محمود"), User("خالد حسن"));

        var host = RenderWithProviders<AdminUsers>();

        host.WaitForAssertion(() => host.FindAll(".user-name").Count.ShouldBe(2));
        var text = TextOf(host);
        text.ShouldContain("سارة محمود");
        text.ShouldContain("خالد حسن");
        text.ShouldContain("نشط");
    }

    [Fact]
    public void StatusChips_UseTokenColours_AndAlwaysShowAnIconNextToTheText()
    {
        var locked = User("خالد حسن");
        locked.IsLockedOut = true;
        locked.MustChangePassword = true;
        var inactive = User("منى علي");
        inactive.IsActive = false;
        GivenUsers(User("سارة محمود"), locked, inactive);

        var host = RenderWithProviders<AdminUsers>();

        host.WaitForAssertion(() => host.FindAll(".user-name").Count.ShouldBe(3));
        var chips = host.FindComponents<MudBlazor.MudChip<string>>()
            .Select(c => (Text: c.Find(".mud-chip-content").TextContent.Trim(), c.Instance.Color, c.Instance.Icon))
            .ToList();
        chips.ShouldContain(("نشط", MudBlazor.Color.Success, MudBlazor.Icons.Material.Outlined.CheckCircle));
        chips.ShouldContain(("مقفل مؤقتاً", MudBlazor.Color.Error, MudBlazor.Icons.Material.Outlined.Lock));
        chips.ShouldContain(("يجب تغيير كلمة المرور", MudBlazor.Color.Warning, MudBlazor.Icons.Material.Outlined.Warning));
        chips.ShouldContain(("موقوف", MudBlazor.Color.Default, MudBlazor.Icons.Material.Outlined.Block));
        chips.ShouldAllBe(c => !string.IsNullOrEmpty(c.Icon));
        host.FindAll(".mud-chip svg").Count.ShouldBe(chips.Count);
    }

    [Fact]
    public void Create_ShowsTemporaryPasswordOnce()
    {
        GivenUsers();
        var created = User("مستخدم جديد");
        Api.CreateAdminUserAsync(Arg.Any<CreateAdminUserRequest>(), Arg.Any<CancellationToken>())
            .Returns(FakeApi.Versioned(new CreateAdminUserResponse { AdminUser = created, TemporaryPassword = "Temp-Pass-12345" }, "\"1\"", 201));
        var host = RenderWithProviders<AdminUsers>();

        host.Find(".create-user").Click();
        host.WaitForAssertion(() => host.FindAll(".admin-user-dialog .field-email input").Count.ShouldBe(1));
        host.Find(".field-email input").Change("new@zebda.test");
        host.Find(".field-name input").Change("مستخدم جديد");
        host.Find(".save-user").Click();

        host.WaitForAssertion(() => host.Find("[data-testid=temporary-password]").TextContent.ShouldBe("Temp-Pass-12345"));
        host.FindAll("[data-testid=temporary-password]").Count.ShouldBe(1);

        // Closing the dialog removes the password from the page for good.
        host.FindAll(".temporary-password-dialog button").Single(b => b.TextContent.Contains("تم", StringComparison.Ordinal)).Click();
        host.WaitForAssertion(() => host.FindAll("[data-testid=temporary-password]").ShouldBeEmpty());
        host.Markup.ShouldNotContain("Temp-Pass-12345");
    }

    [Fact]
    public void Edit_PreconditionFailed_ShowsReloadMessage_AndReloadsUser()
    {
        var user = User("سارة محمود");
        GivenUsers(user);
        Api.GetAdminUserAsync(user.Id, Arg.Any<CancellationToken>()).Returns(FakeApi.Versioned(user, "\"7\""));
        Api.UpdateAdminUserAsync(user.Id, Arg.Any<string>(), Arg.Any<UpdateAdminUserRequest>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(FakeApi.Problem(412, "common.precondition_failed", "تم تعديل البيانات من مستخدم آخر، أعد التحميل وحاول مرة أخرى"));
        var host = RenderWithProviders<AdminUsers>();
        host.WaitForAssertion(() => host.FindAll(".edit-user").Count.ShouldBe(1));

        host.Find(".edit-user").Click();
        host.WaitForAssertion(() => host.FindAll(".admin-user-dialog .save-user").Count.ShouldBe(1));
        host.WaitForAssertion(() => host.Find(".save-user").HasAttribute("disabled").ShouldBeFalse());
        host.Find(".save-user").Click();

        host.WaitForAssertion(() => TextOf(host).ShouldContain("تم تعديل البيانات من مستخدم آخر، أعد التحميل وحاول مرة أخرى"));
        Api.Received(1).UpdateAdminUserAsync(user.Id, "\"7\"", Arg.Any<UpdateAdminUserRequest>(), Arg.Any<CancellationToken>());
        Api.Received(2).GetAdminUserAsync(user.Id, Arg.Any<CancellationToken>());
    }
}
