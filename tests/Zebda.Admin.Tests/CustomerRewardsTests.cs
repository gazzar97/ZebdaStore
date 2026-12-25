using System.Net;
using AngleSharp.Dom;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using MudBlazor;
using MudBlazor.Extensions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Zebda.Admin.Components.Dialogs;
using Zebda.Admin.Components.Shared;
using Zebda.ApiClient;
using CustomerDetailsPage = Zebda.Admin.Components.Pages.CustomerDetails;

namespace Zebda.Admin.Tests;

internal static class RewardFakes
{
    public static readonly DateTimeOffset Now = new(2026, 12, 23, 10, 0, 0, TimeSpan.Zero);

    public static AdminRewardLedgerItem Item(long amount, long? remaining = null, RewardEntryState state = RewardEntryState.Available, DateTimeOffset? expiresAt = null) => new()
    {
        Id = Guid.NewGuid(),
        Type = RewardEntryType.Adjustment,
        State = state,
        Amount = amount,
        Remaining = remaining,
        Label = "تعديل من خدمة العملاء",
        ExpiresAt = expiresAt,
        CreatedAt = new DateTimeOffset(2026, 12, 20, 22, 30, 0, TimeSpan.Zero),
    };

    public static AdminCustomerRewardsResponse Rewards(long available = 0, long pending = 0, int? total = null, params AdminRewardLedgerItem[] items) => new()
    {
        Available = available,
        Pending = pending,
        DefaultExpiryDays = 45,
        Entries = new PagedResponseOfAdminRewardLedgerItem { Items = items, Page = 1, PageSize = 20, TotalCount = total ?? items.Length },
    };
}

/// <summary>P5 A4b AC 1–5: the rewards tab of A07 and its adjustment dialog.</summary>
public sealed class CustomerRewardsTests : ComponentTestBase
{
    private const string Reason = "تعويض عن تأخير";

    private readonly AdminCustomerDetails _customer = CustomerFakes.Details();
    private readonly List<(Guid Key, long Amount, string Reason)> _sent = [];

    public CustomerRewardsTests() => Services.AddSingleton<TimeProvider>(new FakeTimeProvider(RewardFakes.Now));

    private void GivenRewards(AdminCustomerRewardsResponse rewards) =>
        Api.AdminGetCustomerRewardsAsync(_customer.Id, Arg.Any<int?>(), Arg.Any<int?>(), Arg.Any<CancellationToken>()).Returns(rewards);

    /// <summary>The answers to the adjustments, in order; what was sent is recorded.</summary>
    private void GivenAnswers(params Func<Task<AdminRewardLedgerItem>>[] answers)
    {
        var next = 0;
        Api.AdminAdjustCustomerRewardsAsync(_customer.Id, Arg.Any<Guid>(), Arg.Any<AdjustRewardsRequest>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            var request = call.Arg<AdjustRewardsRequest>();
            _sent.Add((call.ArgAt<Guid>(1), request.Amount, request.Reason));
            return answers[next++]();
        });
    }

    private static Task<AdminRewardLedgerItem> Created() => Task.FromResult(RewardFakes.Item(1));

    private static Func<Task<AdminRewardLedgerItem>> Fails(Exception exception) => () => Task.FromException<AdminRewardLedgerItem>(exception);

    private void SignIn(params string[] more) => SignInWith([AdminPermissions.CustomersRead, .. more]);

    private IRenderedComponent<ProvidersHost> OpenTab()
    {
        Api.AdminGetCustomerAsync(_customer.Id, Arg.Any<CancellationToken>()).Returns(_customer);
        Api.AdminListCustomerOrdersAsync(_customer.Id, Arg.Any<int?>(), Arg.Any<int?>(), Arg.Any<CancellationToken>()).Returns(OrderFakes.Page());
        var host = Render<ProvidersHost>(p => p.AddChildContent<CustomerDetailsPage>(e => e.Add(x => x.Id, _customer.Id)));
        host.WaitForAssertion(() => host.FindAll(".mud-tab").Count.ShouldBe(4));
        host.FindAll(".mud-tab").Select(t => Text(t)).ShouldBe(["البيانات والعناوين", "الطلبات", "رصيد المكافآت", "الأجهزة"]);
        host.FindAll(".mud-tab")[2].Click();
        host.WaitForAssertion(() => host.FindAll(".rewards-summary, .rewards-error").Count.ShouldBe(1));
        return host;
    }

    private IRenderedComponent<ProvidersHost> OpenDialog(long available = 0)
    {
        SignIn(AdminPermissions.RewardsAdjust);
        GivenRewards(RewardFakes.Rewards(available));
        var host = OpenTab();
        host.Find(".action-adjust-rewards").Click();
        host.WaitForAssertion(() => host.FindAll(".reward-adjustment-dialog").Count.ShouldBe(1));
        return host;
    }

    private static void Fill(IRenderedComponent<ProvidersHost> host, string amount, string reason = Reason, bool deduct = false)
    {
        host.Find(deduct ? ".direction-deduct input" : ".direction-add input").Click();
        host.Find(".field-amount input").Change(amount);
        host.Find(".field-reason textarea").Input(reason);
        host.Find(".continue-adjustment").Click();
    }

    private static string Text(IElement element) => WebUtility.HtmlDecode(element.TextContent).Trim();

    private static string[] Cells(IElement row) => [.. row.QuerySelectorAll("td").Select(Text)];

    private void ShouldHaveLoaded(int times) => Api.Received(times).AdminGetCustomerRewardsAsync(_customer.Id, 1, CustomerDetailsPage.RewardsPageSize, Arg.Any<CancellationToken>());

    // AC 1
    [Fact]
    public void Tab_ShowsTheBalance_AndEveryKindOfRow()
    {
        SignIn(AdminPermissions.OrdersRead);
        var spent = RewardFakes.Item(-1_000);
        (spent.OrderId, spent.OrderNumber) = (Guid.NewGuid(), "ZB-260001");
        var lot = RewardFakes.Item(1_500, 700, expiresAt: RewardFakes.Now.AddTicks(1));
        (lot.Reason, lot.AdminFullName) = (Reason, "منى المسؤولة");
        GivenRewards(RewardFakes.Rewards(
            700,
            2_000,
            null,
            lot,
            spent,
            RewardFakes.Item(2_000, null, RewardEntryState.Pending),
            RewardFakes.Item(500, 0, expiresAt: RewardFakes.Now.AddDays(9)),
            RewardFakes.Item(300, 300, expiresAt: RewardFakes.Now),
            RewardFakes.Item(0)));

        var host = OpenTab();

        Text(host.Find(".rewards-available")).ShouldBe(MoneyFormat.Format(700));
        Text(host.Find(".rewards-pending")).ShouldBe(MoneyFormat.Format(2_000));
        host.FindAll(".rewards-debt").ShouldBeEmpty();
        host.FindAll(".rewards-ledger thead th").Select(Text).ShouldBe(["التاريخ", "العملية", "المبلغ", "المتبقي", "ينتهي في", "الطلب", "السبب", "بواسطة"]);
        var rows = host.FindAll(".rewards-ledger tbody tr").Select(Cells).ToList();
        const string Created = "2026/12/21 00:30"; // Cairo, the next day.
        const string Label = "تعديل من خدمة العملاء";
        rows.Count.ShouldBe(6);
        rows[0].ShouldBe([Created, Label, "15.00 ج.م", "7.00 ج.م", "2026/12/23 12:00", "—", Reason, "منى المسؤولة"]);
        rows[1].ShouldBe([Created, Label, "\u2066-10.00\u2069 ج.م", "—", "—", "ZB-260001", "—", "—"]);
        rows[2][1].ShouldContain("قيد الانتظار");
        rows[2][3..5].ShouldBe(["—", "—"]);
        rows[3][3..5].ShouldBe(["0.00 ج.م", "—"]); // Used up: its date would confuse.
        rows[4][3..5].ShouldBe(["3.00 ج.م", "انتهى 2026/12/23 12:00"]); // The daily job has not run yet.
        rows[5][2..5].ShouldBe(["0.00 ج.م", "—", "—"]);
        host.FindAll(".reward-pending svg").Count.ShouldBe(1);
        host.Find("a.reward-order-link").GetAttribute("href").ShouldBe($"/orders/{spent.OrderId}");
        ShouldHaveLoaded(1);
    }

    [Fact]
    public void Debt_IsShownWithIconColourAndText()
    {
        SignIn();
        GivenRewards(RewardFakes.Rewards(-500));

        var host = OpenTab();

        Text(host.Find(".rewards-available")).ShouldBe(MoneyFormat.Format(-500));
        host.Find(".rewards-available").ClassList.ShouldContain("mud-error-text");
        Text(host.Find(".rewards-debt")).ShouldBe("على العميل دين، وأي رصيد جديد يسدده أولاً");
        host.FindAll(".rewards-debt svg").ShouldNotBeEmpty();
    }

    [Fact]
    public void CustomerWithoutCredit_ShowsZeroAndTheEmptyText()
    {
        SignIn();
        GivenRewards(RewardFakes.Rewards());

        var host = OpenTab();

        Text(host.Find(".rewards-available")).ShouldBe("0.00 ج.م");
        host.FindAll(".rewards-debt, .rewards-pagination").ShouldBeEmpty();
        Text(host.Find(".rewards-empty")).ShouldBe("لا توجد حركات على الرصيد");
    }

    [Fact]
    public void WithoutOrdersRead_TheOrderNumberIsText()
    {
        SignIn();
        var spent = RewardFakes.Item(-1_000);
        (spent.OrderId, spent.OrderNumber) = (Guid.NewGuid(), "ZB-260001");
        GivenRewards(RewardFakes.Rewards(0, 0, null, spent));

        var host = OpenTab();

        host.FindAll(".rewards-ledger a").ShouldBeEmpty();
        Text(host.Find(".reward-order-number")).ShouldBe("ZB-260001");
    }

    [Fact]
    public async Task Paging_CallsTheApiWithThePage()
    {
        SignIn();
        GivenRewards(RewardFakes.Rewards(0, 0, 41, RewardFakes.Item(5, 0)));
        Api.AdminGetCustomerRewardsAsync(_customer.Id, 3, 20, Arg.Any<CancellationToken>()).Returns(RewardFakes.Rewards(0, 0, 41, RewardFakes.Item(4_100, 0)));
        var host = OpenTab();
        var pagination = host.FindComponent<MudPagination>();
        pagination.Instance.GetState(p => p.Count).ShouldBe(3);

        await host.InvokeAsync(() => pagination.Instance.SelectedChanged.InvokeAsync(3));

        host.WaitForAssertion(() => Text(host.Find(".reward-amount")).ShouldBe("41.00 ج.م"));
        host.FindComponent<MudPagination>().Instance.GetState(p => p.Selected).ShouldBe(3);
    }

    /// <summary>Two page changes in a row: the slower first answer must not replace the second.</summary>
    [Fact]
    public async Task AnOlderLoadThatAnswersLate_IsIgnored()
    {
        SignIn();
        GivenRewards(RewardFakes.Rewards(0, 0, 60, RewardFakes.Item(100, 0)));
        var slow = new TaskCompletionSource<AdminCustomerRewardsResponse>();
        Api.AdminGetCustomerRewardsAsync(_customer.Id, 2, 20, Arg.Any<CancellationToken>()).Returns(slow.Task);
        Api.AdminGetCustomerRewardsAsync(_customer.Id, 3, 20, Arg.Any<CancellationToken>()).Returns(RewardFakes.Rewards(0, 0, 60, RewardFakes.Item(300, 0)));
        var host = OpenTab();
        var pagination = host.FindComponent<MudPagination>();

        var second = host.InvokeAsync(() => pagination.Instance.SelectedChanged.InvokeAsync(2));
        await host.InvokeAsync(() => pagination.Instance.SelectedChanged.InvokeAsync(3));
        slow.SetResult(RewardFakes.Rewards(0, 0, 60, RewardFakes.Item(200, 0)));
        await second;

        host.WaitForAssertion(() => Text(host.Find(".reward-amount")).ShouldBe("3.00 ج.م"));
    }

    [Fact]
    public void ALoadError_ShowsTheApiTitle_WithoutABalanceOrTheButton_AndCanBeRepeated()
    {
        SignIn(AdminPermissions.RewardsAdjust);
        Api.AdminGetCustomerRewardsAsync(_customer.Id, Arg.Any<int?>(), Arg.Any<int?>(), Arg.Any<CancellationToken>())
            .Returns(_ => throw FakeApi.Problem(500, "common.unexpected", "حدث خطأ في الخادم"), _ => Task.FromResult(RewardFakes.Rewards(700)));

        var host = OpenTab();

        Text(host.Find(".rewards-error")).ShouldBe("حدث خطأ في الخادم");
        host.FindAll(".rewards-summary, .rewards-ledger, .rewards-empty, .action-adjust-rewards").ShouldBeEmpty();
        host.Find(".rewards-reload").Click();
        host.WaitForAssertion(() => Text(host.Find(".rewards-available")).ShouldBe("7.00 ج.م"));
        host.FindAll(".rewards-error").ShouldBeEmpty();
    }

    // AC 2
    [Theory]
    [InlineData(CustomerStatus.Active, true, true)]
    [InlineData(CustomerStatus.Blocked, true, true)]
    [InlineData(CustomerStatus.PendingDeletion, true, true)]
    [InlineData(CustomerStatus.Deleted, true, false)]
    [InlineData(CustomerStatus.Active, false, false)]
    public void TheButton_NeedsThePermission_AndACustomerWhoIsNotDeleted(CustomerStatus status, bool permission, bool shown)
    {
        SignIn(permission ? [AdminPermissions.RewardsAdjust] : [AdminPermissions.CustomersManage]);
        _customer.Status = status;
        GivenRewards(RewardFakes.Rewards(700, 0, null, RewardFakes.Item(700, 700)));

        var host = OpenTab();

        host.FindAll(".action-adjust-rewards").Count.ShouldBe(shown ? 1 : 0);
        host.FindAll(".rewards-ledger tbody tr").Count.ShouldBe(1);
    }

    // AC 3 and 4
    [Theory]
    [InlineData(false, "10", 1_000, "إضافة 10.00 ج.م لرصيد منى أحمد؟")]
    [InlineData(true, "10", -1_000, "خصم 10.00 ج.م من رصيد منى أحمد؟")]
    [InlineData(false, "0.01", 1, "إضافة 0.01 ج.م لرصيد منى أحمد؟")]
    [InlineData(true, "١٢٫٥", -1_250, "خصم 12.50 ج.م من رصيد منى أحمد؟")]
    [InlineData(false, "9999999", 999_999_900, "إضافة 9,999,999.00 ج.م لرصيد منى أحمد؟")] // The API knows the limit (D-078).
    public void Adjustment_IsSentAfterTheConfirmation_AndReloadsTheTab(bool deduct, string amount, long piastres, string question)
    {
        var host = OpenDialog();
        GivenAnswers(Created);

        Fill(host, amount, $"  {Reason}  ", deduct);

        host.WaitForAssertion(() => Text(host.Find(".adjustment-question")).ShouldBe(question));
        _sent.ShouldBeEmpty();
        ShouldBeLocked(host);
        ShouldHaveLoaded(1);
        GivenRewards(RewardFakes.Rewards(4_242, 0, null, RewardFakes.Item(piastres)));
        host.Find(".confirm-adjustment").Click();

        host.WaitForAssertion(() => host.FindAll(".reward-adjustment-dialog").ShouldBeEmpty());
        var (key, sentAmount, reason) = _sent.ShouldHaveSingleItem();
        (key == Guid.Empty, sentAmount, reason).ShouldBe((false, piastres, Reason));
        TextOf(host).ShouldContain("تم تعديل الرصيد");
        host.WaitForAssertion(() => Text(host.Find(".rewards-available")).ShouldBe("42.42 ج.م"));
        host.FindAll(".rewards-ledger tbody tr").Count.ShouldBe(1);
        ShouldHaveLoaded(2);
    }

    [Theory]
    [InlineData("", Reason, true, false)]
    [InlineData("0", Reason, true, false)]
    [InlineData("-5", Reason, true, false)]
    [InlineData("1.234", Reason, true, false)]
    [InlineData("1.000", Reason, true, false)] // Perhaps meant as a thousand.
    [InlineData("١٫٠٠٠", Reason, true, false)]
    [InlineData("1,000", Reason, true, false)]
    [InlineData("5", " ab ", false, true)]
    [InlineData("5", "", false, true)]
    [InlineData("0", "", true, true)]
    public void InvalidInput_ShowsTheFieldError_AndNeverReachesTheConfirmation(string amount, string reason, bool amountError, bool reasonError)
    {
        var host = OpenDialog();
        GivenAnswers(Created);

        Fill(host, amount, reason);

        host.WaitForAssertion(() =>
            (TextOf(host).Contains(PriceForm.AmountError, StringComparison.Ordinal), TextOf(host).Contains(RewardAdjustmentDialog.ReasonError, StringComparison.Ordinal))
                .ShouldBe((amountError, reasonError)));
        host.FindAll(".confirm-adjustment, .adjustment-question").ShouldBeEmpty();
        _sent.ShouldBeEmpty();
    }

    [Fact]
    public void ReasonOfThreeCharacters_IsAccepted()
    {
        var host = OpenDialog();

        Fill(host, "5", "abc");

        host.WaitForAssertion(() => host.FindAll(".confirm-adjustment").Count.ShouldBe(1));
    }

    [Fact]
    public void Dialog_TellsWhatEachDirectionDoes_AndThatTheReasonIsForStaff()
    {
        var host = OpenDialog(available: -500);

        Text(host.Find(".adjustment-effect")).ShouldBe("ينتهي الرصيد بعد 45 يوماً");
        Text(host.Find(".adjustment-debt")).ShouldBe("سيُسدَّد الدين أولاً");
        TextOf(host).ShouldContain("للموظفين فقط، لا يظهر للعميل. لا تكتب بيانات شخصية");
        host.Find(".field-reason textarea").GetAttribute("maxlength").ShouldBe("200");
        TextOf(host).ShouldContain("0 / 200");
        host.Find(".field-reason textarea").Input("abcd");
        host.WaitForAssertion(() => TextOf(host).ShouldContain("4 / 200"));

        host.Find(".direction-deduct input").Click();

        host.WaitForAssertion(() => Text(host.Find(".adjustment-effect")).ShouldBe("يُخصم من الرصيد الأقرب انتهاءً"));
        host.FindAll(".adjustment-debt").ShouldBeEmpty();
    }

    [Fact]
    public void WithoutDebt_NothingIsSaidAboutIt() => OpenDialog(available: 0).FindAll(".adjustment-debt").ShouldBeEmpty();

    [Fact]
    public void Back_ReturnsToTheInput_AndCancel_SendsAndReloadsNothing()
    {
        var host = OpenDialog();
        Fill(host, "10");

        host.WaitForElement(".back-adjustment").Click();

        host.WaitForAssertion(() => host.FindAll(".confirm-adjustment, .adjustment-question").ShouldBeEmpty());
        host.Find(".field-amount input").GetAttribute("value").ShouldBe("10");
        host.Find(".field-amount input").HasAttribute("readonly").ShouldBeFalse();
        host.Find(".cancel-adjustment").Click();
        host.WaitForAssertion(() => host.FindAll(".reward-adjustment-dialog").ShouldBeEmpty());
        _sent.ShouldBeEmpty();
        ShouldHaveLoaded(1);
    }

    /// <summary>«تأكيد» appears where «متابعة» was.</summary>
    [Fact]
    public async Task TheSecondClickOfADoubleClick_DoesNotConfirm()
    {
        var host = OpenDialog();
        GivenAnswers(Created);
        Fill(host, "10");

        await host.WaitForElement(".confirm-adjustment").ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs { Detail = 2 });

        _sent.ShouldBeEmpty();
        host.FindAll(".confirm-adjustment").Count.ShouldBe(1);
    }

    [Fact]
    public void WhileSending_TheButtonsAreDisabled_AndOnlyButtonsCloseTheDialog()
    {
        var host = OpenDialog();
        var answer = new TaskCompletionSource<AdminRewardLedgerItem>();
        GivenAnswers(() => answer.Task);
        Fill(host, "10");

        host.WaitForElement(".confirm-adjustment").Click();

        host.WaitForAssertion(() => host.Find(".confirm-adjustment").HasAttribute("disabled").ShouldBeTrue());
        host.Find(".back-adjustment").HasAttribute("disabled").ShouldBeTrue();
        ShouldBeLocked(host);
        var options = host.FindComponent<MudDialogContainer>().Instance.GetState(c => c.Options);
        (options.BackdropClick, options.CloseOnEscapeKey).ShouldBe((false, false));
        answer.SetResult(RewardFakes.Item(1_000));
        host.WaitForAssertion(() => host.FindAll(".reward-adjustment-dialog").ShouldBeEmpty());
        _sent.Count.ShouldBe(1);
    }

    // AC 5
    [Theory]
    [InlineData(409, "rewards.insufficient_balance", "رصيد العميل لا يكفي لهذا الخصم", null)]
    [InlineData(400, "common.validation_failed", "البيانات غير صحيحة", "{\"amount\":[\"المبلغ يجب ألا يزيد عن 777 جنيه\"]}")]
    [InlineData(400, "common.validation_failed", "البيانات غير صحيحة", "{\"reason\":[\"النص يحتوي على رمز غير مسموح به\"]}")]
    [InlineData(400, "common.validation_failed", "البيانات غير صحيحة", "{\"other\":[\"x\"]}")]
    [InlineData(422, "common.idempotency_key_reused", "تم استخدام المفتاح", null)]
    [InlineData(404, "common.not_found", "العنصر المطلوب غير موجود", null)]
    public void ADefiniteAnswer_KeepsTheInput_AndTheNextSubmissionHasANewKey(int status, string code, string title, string? errors)
    {
        var host = OpenDialog();
        GivenAnswers(Fails(FakeApi.Problem(status, code, title, errors)), Created);
        Fill(host, "10", deduct: true);
        host.WaitForElement(".confirm-adjustment").Click();

        host.WaitForAssertion(() => host.FindAll(".continue-adjustment").Count.ShouldBe(1));
        var onField = errors is not null && !errors.Contains("other", StringComparison.Ordinal);
        TextOf(host).ShouldContain(onField ? errors!.Split('"')[3] : title);
        host.FindAll(".adjustment-error").Count.ShouldBe(onField ? 0 : 1);
        host.FindAll(".result-unknown, .retry-adjustment").ShouldBeEmpty();
        host.Find(".field-amount input").GetAttribute("value").ShouldBe("10");
        host.Find(".field-amount input").HasAttribute("readonly").ShouldBeFalse();

        host.Find(".field-amount input").Change("8");
        host.Find(".continue-adjustment").Click();
        host.WaitForAssertion(() => host.FindAll(".confirm-adjustment").Count.ShouldBe(1));
        host.FindAll(".adjustment-error").ShouldBeEmpty();
        host.Find(".confirm-adjustment").Click();

        host.WaitForAssertion(() => _sent.Select(s => s.Amount).ShouldBe([-1_000, -800]));
        _sent[0].Key.ShouldNotBe(_sent[1].Key);
    }

    [Theory]
    [InlineData("no answer", ApiCaller.ConnectionError)]
    [InlineData("timeout", ApiCaller.ConnectionError)]
    [InlineData("500", "عنوان الخطأ")]
    [InlineData("in progress", "عنوان الخطأ")]
    public void AnUnknownResult_LocksTheFields_AndRepeatsTheSameRequest(string kind, string error)
    {
        var host = OpenDialog();
        GivenAnswers(Fails(Unknown(kind)), Fails(Unknown(kind)), Created);
        Fill(host, "10");
        host.WaitForElement(".confirm-adjustment").Click();

        for (var attempt = 1; attempt <= 2; attempt++)
        {
            host.WaitForAssertion(() => host.FindAll(".retry-adjustment").Count.ShouldBe(1));
            _sent.Count.ShouldBe(attempt);
            Text(host.Find(".adjustment-error")).ShouldBe(error);
            Text(host.Find(".result-unknown")).ShouldBe(ResultUnknownAlert.Text);
            ShouldBeLocked(host);
            host.FindAll(".reward-adjustment-dialog .mud-dialog-actions button").Select(Text).ShouldBe(["إغلاق", "إعادة المحاولة"]);
            ShouldHaveLoaded(1);
            host.Find(".retry-adjustment").Click();
        }

        host.WaitForAssertion(() => host.FindAll(".reward-adjustment-dialog").ShouldBeEmpty());
        _sent.ShouldBe([_sent[0], _sent[0], _sent[0]]);
        (_sent[0].Amount, _sent[0].Reason).ShouldBe((1_000, Reason));
        host.WaitForAssertion(() => ShouldHaveLoaded(2));
    }

    [Fact]
    public void ClosingAfterAnUnknownResult_ReloadsTheTab_WithoutSayingThatItWorked()
    {
        var host = OpenDialog();
        GivenAnswers(Fails(new HttpRequestException()));
        Fill(host, "10");
        host.WaitForElement(".confirm-adjustment").Click();
        host.WaitForAssertion(() => host.FindAll(".close-unknown").Count.ShouldBe(1));
        GivenRewards(RewardFakes.Rewards(1_000, 0, null, RewardFakes.Item(1_000, 1_000)));

        host.Find(".close-unknown").Click();

        host.WaitForAssertion(() => Text(host.Find(".rewards-available")).ShouldBe("10.00 ج.م"));
        host.FindAll(".reward-adjustment-dialog").ShouldBeEmpty();
        TextOf(host).ShouldNotContain("تم تعديل الرصيد");
        _sent.Count.ShouldBe(1);
    }

    [Fact]
    public void ARepeatThatIsRefused_UnlocksTheInput_AndTheNextKeyIsNew()
    {
        var host = OpenDialog();
        GivenAnswers(Fails(new HttpRequestException()), Fails(FakeApi.Problem(409, "rewards.insufficient_balance", "رصيد العميل لا يكفي لهذا الخصم")), Created);
        Fill(host, "10", deduct: true);
        host.WaitForElement(".confirm-adjustment").Click();
        host.WaitForAssertion(() => host.FindAll(".retry-adjustment").Count.ShouldBe(1));

        host.Find(".retry-adjustment").Click();

        host.WaitForAssertion(() => host.FindAll(".continue-adjustment").Count.ShouldBe(1));
        host.FindAll(".result-unknown").ShouldBeEmpty();
        host.Find(".continue-adjustment").Click();
        host.WaitForElement(".confirm-adjustment").Click();
        host.WaitForAssertion(() => _sent.Count.ShouldBe(3));
        _sent[1].ShouldBe(_sent[0]);
        _sent[2].Key.ShouldNotBe(_sent[0].Key);
    }

    /// <summary>P5 A5: the new row is on page 1.</summary>
    [Fact]
    public async Task AnAdjustmentOnPage2_LoadsPage1()
    {
        SignIn(AdminPermissions.RewardsAdjust);
        GivenRewards(RewardFakes.Rewards(0, 0, 41, RewardFakes.Item(5, 0)));
        GivenAnswers(Created);
        var host = OpenTab();
        var pagination = host.FindComponent<MudPagination>();
        await host.InvokeAsync(() => pagination.Instance.SelectedChanged.InvokeAsync(2));
        host.WaitForAssertion(() => host.FindComponent<MudPagination>().Instance.GetState(p => p.Selected).ShouldBe(2));
        ShouldHaveLoaded(1);
        host.Find(".action-adjust-rewards").Click();
        host.WaitForAssertion(() => host.FindAll(".reward-adjustment-dialog").Count.ShouldBe(1));
        Fill(host, "10");

        host.WaitForElement(".confirm-adjustment").Click();

        host.WaitForAssertion(() => ShouldHaveLoaded(2));
        host.WaitForAssertion(() => host.FindComponent<MudPagination>().Instance.GetState(p => p.Selected).ShouldBe(1));
    }

    /// <summary>The balance on the page was not the current one.</summary>
    [Fact]
    public void CancellingAfterARefusal_ReloadsTheTab()
    {
        var host = OpenDialog();
        GivenAnswers(Fails(FakeApi.Problem(409, "rewards.insufficient_balance", "رصيد العميل لا يكفي لهذا الخصم")));
        Fill(host, "10", deduct: true);
        host.WaitForElement(".confirm-adjustment").Click();
        host.WaitForAssertion(() => host.FindAll(".cancel-adjustment").Count.ShouldBe(1));

        host.Find(".cancel-adjustment").Click();

        host.WaitForAssertion(() => ShouldHaveLoaded(2));
    }

    private static Exception Unknown(string kind) => kind switch
    {
        "no answer" => new HttpRequestException("connection reset"),
        "timeout" => new TaskCanceledException("HttpClient.Timeout", new TimeoutException()),
        "500" => FakeApi.Problem(500, "common.unexpected", "عنوان الخطأ"),
        _ => FakeApi.Problem(409, "common.idempotency_in_progress", "عنوان الخطأ"),
    };

    private static void ShouldBeLocked(IRenderedComponent<ProvidersHost> host)
    {
        host.Find(".field-amount input").HasAttribute("readonly").ShouldBeTrue();
        host.Find(".field-reason textarea").HasAttribute("readonly").ShouldBeTrue();
        host.FindAll(".field-direction input").Select(i => i.HasAttribute("disabled")).ShouldBe([true, true]);
    }
}
