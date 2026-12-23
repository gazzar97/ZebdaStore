using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Zebda.Admin.Components.Pages;
using Zebda.ApiClient;

namespace Zebda.Admin.Tests;

/// <summary>AC28: audit filters use Cairo calendar days and the diff highlights changes.</summary>
public sealed class AuditLogsPageTests : ComponentTestBase
{
    private void GivenEntries(params AuditLogEntryResponse[] entries)
    {
        Api.ListAdminUsersAsync(Arg.Any<string?>(), Arg.Any<bool?>(), Arg.Any<int?>(), Arg.Any<int?>(), Arg.Any<CancellationToken>())
            .Returns(new PagedResponseOfAdminUserResponse { Items = [], Page = 1, PageSize = 100 });
        Api.ListAuditLogsAsync(Arg.Any<Guid?>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<DateTimeOffset?>(), Arg.Any<DateTimeOffset?>(), Arg.Any<int?>(), Arg.Any<int?>(), Arg.Any<CancellationToken>())
            .Returns(new PagedResponseOfAuditLogEntryResponse { Items = entries, Page = 1, PageSize = 20, TotalCount = entries.Length });
    }

    [Fact]
    public void CairoDayFilter_IsSentAsUtcHalfOpenRange()
    {
        GivenEntries();
        Services.GetRequiredService<NavigationManager>().NavigateTo("/audit-logs?from=2026-12-10&to=2026-12-10&action=Update");

        var host = RenderWithProviders<AuditLogs>();

        host.WaitForAssertion(() => Api.Received().ListAuditLogsAsync(
            null,
            null,
            "Update",
            new DateTimeOffset(2026, 12, 9, 22, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 12, 10, 22, 0, 0, TimeSpan.Zero),
            1,
            20,
            Arg.Any<CancellationToken>()));
    }

    [Fact]
    public void ExpandingAnEntry_HighlightsChangedFields()
    {
        var entry = new AuditLogEntryResponse
        {
            Id = Guid.NewGuid(),
            AdminUserId = Guid.NewGuid(),
            AdminFullName = "مدير التجربة",
            Action = "Update",
            EntityType = "AdminUser",
            EntityId = Guid.NewGuid().ToString(),
            Before = new JsonElement { AdditionalProperties = new Dictionary<string, object> { ["FullName"] = "قديم", ["Email"] = "a@zebda.test" } },
            After = new JsonElement { AdditionalProperties = new Dictionary<string, object> { ["FullName"] = "جديد", ["Email"] = "a@zebda.test" } },
            CreatedAt = DateTimeOffset.UtcNow,
        };
        GivenEntries(entry);
        Services.GetRequiredService<NavigationManager>().NavigateTo("/audit-logs");
        var host = RenderWithProviders<AuditLogs>();
        host.WaitForAssertion(() => host.FindAll(".toggle-diff").Count.ShouldBe(1));

        host.Find(".toggle-diff").Click();

        host.WaitForAssertion(() => host.FindAll(".diff-table tbody tr").Count.ShouldBe(2));
        var changed = host.FindAll(".diff-table tr.changed");
        changed.Count.ShouldBe(1);
        System.Net.WebUtility.HtmlDecode(changed[0].InnerHtml).ShouldContain("جديد");
    }

    // P5 A4b AC 7
    [Fact]
    public void AnAdjustment_IsShownWithArabicLabels_AndCanBeFiltered()
    {
        GivenEntries(new AuditLogEntryResponse
        {
            Id = Guid.NewGuid(),
            AdminUserId = Guid.NewGuid(),
            Action = "reward_adjustment.create",
            EntityType = "reward_adjustment",
            EntityId = Guid.NewGuid().ToString(),
            After = new JsonElement
            {
                AdditionalProperties = new Dictionary<string, object> { ["customerId"] = Guid.NewGuid(), ["amount"] = -1500, ["reason"] = "سبب", ["expiresAt"] = null! },
            },
            CreatedAt = DateTimeOffset.UtcNow,
        });
        Services.GetRequiredService<NavigationManager>().NavigateTo("/audit-logs?entityType=reward_adjustment");
        var host = RenderWithProviders<AuditLogs>();
        host.WaitForAssertion(() => host.FindAll(".toggle-diff").Count.ShouldBe(1));

        host.Find(".toggle-diff").Click();

        host.WaitForAssertion(() => host.FindAll(".diff-table tbody tr").Count.ShouldBe(4));
        TextOf(host).ShouldContain("إضافة تعديل رصيد");
        host.FindAll(".diff-table tbody tr td:first-child").Select(c => System.Net.WebUtility.HtmlDecode(c.TextContent)).ShouldBe(["العميل", "المبلغ (بالقرش)", "السبب", "ينتهي في"]);
        host.FindAll(".diff-table tbody tr")[1].LastElementChild!.TextContent.ShouldBe("-1500");
        Api.Received().ListAuditLogsAsync(null, "reward_adjustment", null, null, null, 1, 20, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task TheTypeFilter_OffersAdjustmentsAndSettings()
    {
        GivenEntries();
        Services.GetRequiredService<NavigationManager>().NavigateTo("/audit-logs");
        var host = RenderWithProviders<AuditLogs>();
        var filter = host.FindComponents<MudBlazor.MudSelect<string>>().Single(s => s.Instance.Class!.Contains("filter-entity", StringComparison.Ordinal));

        await host.InvokeAsync(filter.Instance.OpenMenu);

        host.WaitForAssertion(() => TextOf(host).ShouldContain("تعديل رصيد"));
        TextOf(host).ShouldContain("إعداد");
        Zebda.Admin.Components.Shared.AdminLabels.Action("app_setting.update").ShouldBe("تعديل إعداد");
    }
}
