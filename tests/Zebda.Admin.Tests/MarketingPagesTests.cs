using System.Net;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Zebda.Admin.Components.Layout;
using Zebda.Admin.Components.Pages;
using Zebda.Admin.Components.Shared;
using Zebda.ApiClient;

namespace Zebda.Admin.Tests;

/// <summary>P3 AC 21: A10 promotions and A11 promo codes — lists, editors, permissions, lifecycle and 412.</summary>
public sealed class MarketingPagesTests : ComponentTestBase
{
    private const string PreconditionTitle = "تم تعديل البيانات من مستخدم آخر، أعد التحميل وحاول مرة أخرى";

    private NavigationManager Navigation => Services.GetRequiredService<NavigationManager>();

    private IRenderedComponent<ProvidersHost> RenderPromotion(Guid? id) =>
        Render<ProvidersHost>(p => p.AddChildContent<PromotionEditor>(e => e.Add(x => x.Id, id)));

    private IRenderedComponent<ProvidersHost> RenderCode(Guid? id) =>
        Render<ProvidersHost>(p => p.AddChildContent<PromoCodeEditor>(e => e.Add(x => x.Id, id)));

    private PromotionResponse GivenPromotion(PromotionResponse promotion)
    {
        Api.AdminListCategoriesAsync(Arg.Any<CancellationToken>()).Returns([]);
        Api.AdminGetPromotionAsync(promotion.Id, Arg.Any<CancellationToken>()).Returns(FakeApi.Versioned(promotion, "\"42\""));
        return promotion;
    }

    private PromoCodeResponse GivenCode(PromoCodeResponse code)
    {
        Api.AdminGetPromoCodeAsync(code.Id, Arg.Any<CancellationToken>()).Returns(FakeApi.Versioned(code, "\"9\""));
        return code;
    }

    [Fact]
    public void PromotionsList_ShowsRows_StatusAndLiveChips_WithoutCreateForReaders()
    {
        SignInWith(AdminPermissions.MarketingRead);
        Api.AdminListPromotionsAsync(Arg.Any<string?>(), Arg.Any<MarketingStatus?>(), Arg.Any<int?>(), Arg.Any<int?>(), Arg.Any<CancellationToken>())
            .Returns(MarketingFakes.Page(MarketingFakes.Promotion(status: MarketingStatus.Active, live: true), MarketingFakes.Promotion("عرض قديم", MarketingStatus.Ended)));
        Navigation.NavigateTo("/promotions");

        var host = RenderWithProviders<Promotions>();

        host.WaitForAssertion(() => host.FindAll(".promotion-name").Count.ShouldBe(2));
        var text = TextOf(host);
        text.ShouldContain("خصم الألبان");
        text.ShouldContain("12.5%");
        text.ShouldContain("السلة كاملة");
        text.ShouldContain(MarketingLabels.Live);
        text.ShouldContain("منتهي");
        host.FindAll(".create-promotion").ShouldBeEmpty();
    }

    [Fact]
    public void PromotionsList_UrlFilters_AreSentToTheApi_AndWritersCanCreate()
    {
        SignInWith(AdminPermissions.MarketingRead, AdminPermissions.MarketingWrite);
        Api.AdminListPromotionsAsync(Arg.Any<string?>(), Arg.Any<MarketingStatus?>(), Arg.Any<int?>(), Arg.Any<int?>(), Arg.Any<CancellationToken>())
            .Returns(MarketingFakes.Page(Array.Empty<PromotionResponse>()));
        Navigation.NavigateTo("/promotions?q=ألبان&status=paused&page=2");

        var host = RenderWithProviders<Promotions>();

        host.WaitForAssertion(() => Api.Received().AdminListPromotionsAsync("ألبان", MarketingStatus.Paused, 2, 20, Arg.Any<CancellationToken>()));
        host.FindAll(".create-promotion").Count.ShouldBe(1);
        TextOf(host).ShouldContain("لا توجد عروض");

        host.Find(".search-box input").Change("خضار");
        host.Find(".search-button").Click();
        host.WaitForAssertion(() =>
        {
            var uri = Uri.UnescapeDataString(Navigation.Uri);
            uri.ShouldContain("q=خضار");
            uri.ShouldContain("status=Paused");
            uri.ShouldNotContain("page=");
        });
    }

    [Fact]
    public void PromotionEditor_ReaderSeesReadOnlyFields_AndNoActions()
    {
        SignInWith(AdminPermissions.MarketingRead);
        var promotion = GivenPromotion(MarketingFakes.Promotion());

        var host = RenderPromotion(promotion.Id);

        host.WaitForAssertion(() => host.FindAll(".field-name input").Count.ShouldBe(1));
        host.Find(".field-name input").HasAttribute("readonly").ShouldBeTrue();
        host.FindAll(".save-promotion").ShouldBeEmpty();
        host.FindAll(".action-activate").ShouldBeEmpty();
        host.Find(".field-value input").GetAttribute("value").ShouldBe("12.5");
        host.Find(".field-max-discount input").GetAttribute("value").ShouldBe("50.00");
    }

    [Theory]
    [InlineData(MarketingStatus.Draft, new[] { "action-activate", "action-end" })]
    [InlineData(MarketingStatus.Active, new[] { "action-pause", "action-end" })]
    [InlineData(MarketingStatus.Paused, new[] { "action-activate", "action-end" })]
    [InlineData(MarketingStatus.Ended, new string[0])]
    public void PromotionEditor_PublisherSeesTheLifecycleButtonsOfTheStatus(MarketingStatus status, string[] expected)
    {
        SignInWith(AdminPermissions.MarketingRead, AdminPermissions.MarketingWrite, AdminPermissions.MarketingPublish);
        var promotion = GivenPromotion(MarketingFakes.Promotion(status: status));

        var host = RenderPromotion(promotion.Id);

        host.WaitForAssertion(() => host.FindAll(".promotion-title").Count.ShouldBe(1));
        string[] all = ["action-activate", "action-pause", "action-end"];
        foreach (var action in all)
        {
            host.FindAll("." + action).Count.ShouldBe(expected.Contains(action) ? 1 : 0, action);
        }

        if (status == MarketingStatus.Ended)
        {
            host.FindAll(".ended-notice").Count.ShouldBe(1);
            host.FindAll(".save-promotion").ShouldBeEmpty();
        }
    }

    [Fact]
    public void PromotionEditor_Activate_CallsTheApi_AndReloads()
    {
        SignInWith(AdminPermissions.MarketingRead, AdminPermissions.MarketingPublish);
        var promotion = GivenPromotion(MarketingFakes.Promotion());
        var host = RenderPromotion(promotion.Id);
        host.WaitForAssertion(() => host.FindAll(".action-activate").Count.ShouldBe(1));

        host.Find(".action-activate").Click();

        host.WaitForAssertion(() => Api.Received(1).AdminActivatePromotionAsync(promotion.Id, Arg.Any<CancellationToken>()));
        host.WaitForAssertion(() => Api.Received(2).AdminGetPromotionAsync(promotion.Id, Arg.Any<CancellationToken>()));
    }

    [Fact]
    public void PromotionEditor_End_AsksForConfirmation_First()
    {
        SignInWith(AdminPermissions.MarketingRead, AdminPermissions.MarketingPublish);
        var promotion = GivenPromotion(MarketingFakes.Promotion(status: MarketingStatus.Active));
        var host = RenderPromotion(promotion.Id);
        host.WaitForAssertion(() => host.FindAll(".action-end").Count.ShouldBe(1));

        host.Find(".action-end").Click();

        host.WaitForAssertion(() => TextOf(host).ShouldContain(MarketingLabels.EndConfirmation));
        Api.DidNotReceive().AdminEndPromotionAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        host.FindAll(".mud-dialog button").Single(b => WebUtility.HtmlDecode(b.TextContent).Contains("إنهاء", StringComparison.Ordinal)).Click();
        host.WaitForAssertion(() => Api.Received(1).AdminEndPromotionAsync(promotion.Id, Arg.Any<CancellationToken>()));
    }

    [Fact]
    public void PromotionEditor_Save_SendsBasisPointsAndPiastres_WithIfMatch_And412Reloads()
    {
        SignInWith(AdminPermissions.MarketingRead, AdminPermissions.MarketingWrite);
        var promotion = GivenPromotion(MarketingFakes.Promotion());
        Api.AdminUpdatePromotionAsync(promotion.Id, Arg.Any<string>(), Arg.Any<PromotionRequest>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(FakeApi.Problem(412, "common.precondition_failed", PreconditionTitle));
        var host = RenderPromotion(promotion.Id);
        host.WaitForAssertion(() => host.FindAll(".field-value input").Count.ShouldBe(1));

        host.Find(".field-name input").Change("خصم الشتاء");
        host.Find(".field-value input").Change("٧٫٥");
        host.Find(".field-min-subtotal input").Change("150");
        host.Find(".save-promotion").Click();

        host.WaitForAssertion(() => TextOf(host).ShouldContain("تم تعديل البيانات من مستخدم آخر"));
        Api.Received(1).AdminUpdatePromotionAsync(
            promotion.Id,
            "\"42\"",
            Arg.Is<PromotionRequest>(r => r.Name == "خصم الشتاء" && r.Value == 750 && r.MinSubtotal == 15000 && r.MaxDiscount == 5000
                && r.Scope == PromotionScope.Cart && r.TargetIds.Count == 0 && r.StartsAt == MarketingFakes.Start && r.Priority == 3),
            Arg.Any<CancellationToken>());
        host.WaitForAssertion(() => Api.Received(2).AdminGetPromotionAsync(promotion.Id, Arg.Any<CancellationToken>()));
    }

    [Fact]
    public void PromotionEditor_InvalidPercent_IsAFieldError_WithoutACall()
    {
        SignInWith(AdminPermissions.MarketingRead, AdminPermissions.MarketingWrite);
        var promotion = GivenPromotion(MarketingFakes.Promotion());
        var host = RenderPromotion(promotion.Id);
        host.WaitForAssertion(() => host.FindAll(".field-value input").Count.ShouldBe(1));

        host.Find(".field-value input").Change("12.345");
        host.Find(".save-promotion").Click();

        host.WaitForAssertion(() => TextOf(host).ShouldContain(MarketingForm.PercentError));
        Api.DidNotReceive().AdminUpdatePromotionAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<PromotionRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public void PromotionEditor_ShowsTargets_AndDeletedOnes()
    {
        SignInWith(AdminPermissions.MarketingRead);
        var promotion = GivenPromotion(MarketingFakes.Promotion(
            scope: PromotionScope.Product,
            targets: [new PromotionTarget { Id = Guid.NewGuid(), Name = "جبنة بيضاء" }, new PromotionTarget { Id = Guid.NewGuid(), Name = null }]));

        var host = RenderPromotion(promotion.Id);

        host.WaitForAssertion(() => host.FindAll(".target-chip").Count.ShouldBe(2));
        var text = TextOf(host);
        text.ShouldContain("جبنة بيضاء");
        text.ShouldContain("عنصر محذوف");
    }

    [Fact]
    public void PromotionEditor_Create_NavigatesToTheNewPromotion()
    {
        SignInWith(AdminPermissions.MarketingRead, AdminPermissions.MarketingWrite);
        Api.AdminListCategoriesAsync(Arg.Any<CancellationToken>()).Returns([]);
        var created = MarketingFakes.Promotion("عرض جديد للسلة");
        Api.AdminCreatePromotionAsync(Arg.Any<PromotionRequest>(), Arg.Any<CancellationToken>()).Returns(FakeApi.Versioned(created, "\"1\"", 201));
        var host = RenderPromotion(null);

        host.Find(".field-name input").Change("عرض جديد للسلة");
        host.Find(".field-value input").Change("10");
        host.Find(".save-promotion").Click();

        host.WaitForAssertion(() => Navigation.Uri.ShouldEndWith($"/promotions/{created.Id}"));
        Api.Received(1).AdminCreatePromotionAsync(Arg.Is<PromotionRequest>(r => r.Name == "عرض جديد للسلة" && r.Value == 1000 && r.DiscountType == DiscountType.Percent), Arg.Any<CancellationToken>());
    }

    [Fact]
    public void PromotionEditor_Unknown_ShowsAWarning()
    {
        SignInWith(AdminPermissions.MarketingRead);
        Api.AdminListCategoriesAsync(Arg.Any<CancellationToken>()).Returns([]);
        var id = Guid.NewGuid();
        Api.AdminGetPromotionAsync(id, Arg.Any<CancellationToken>()).ThrowsAsync(FakeApi.Problem(404, "common.not_found", "العنصر المطلوب غير موجود"));

        var host = RenderPromotion(id);

        host.WaitForAssertion(() => host.FindAll(".promotion-missing").Count.ShouldBe(1));
    }

    [Fact]
    public void PromoCodesList_ShowsUses_AndCodesLtr()
    {
        SignInWith(AdminPermissions.MarketingRead, AdminPermissions.MarketingWrite);
        Api.AdminListPromoCodesAsync(Arg.Any<string?>(), Arg.Any<MarketingStatus?>(), Arg.Any<int?>(), Arg.Any<int?>(), Arg.Any<CancellationToken>())
            .Returns(MarketingFakes.Page(MarketingFakes.Code(), MarketingFakes.Code("WELCOME", MarketingStatus.Active, limit: null, redeemed: 3)));
        Navigation.NavigateTo("/promo-codes");

        var host = RenderWithProviders<PromoCodes>();

        host.WaitForAssertion(() => host.FindAll(".promo-uses").Count.ShouldBe(2));
        host.FindAll(".promo-uses").Select(u => WebUtility.HtmlDecode(u.TextContent).Trim()).ShouldBe(["12 / 500", "3 / بدون حد"]);
        TextOf(host).ShouldContain("25.00 ج.م");
        host.FindAll(".create-promo-code").Count.ShouldBe(1);
    }

    [Fact]
    public void PromoCodeEditor_CodeIsLockedOutsideDraft_AndSentAsNull()
    {
        SignInWith(AdminPermissions.MarketingRead, AdminPermissions.MarketingWrite);
        var code = GivenCode(MarketingFakes.Code(status: MarketingStatus.Active));
        Api.AdminUpdatePromoCodeAsync(code.Id, Arg.Any<string>(), Arg.Any<PromoCodeRequest>(), Arg.Any<CancellationToken>())
            .Returns(FakeApi.Versioned(code, "\"10\""));
        var host = RenderCode(code.Id);
        host.WaitForAssertion(() => host.FindAll(".field-code input").Count.ShouldBe(1));

        host.Find(".field-code input").HasAttribute("disabled").ShouldBeTrue();
        host.Find(".field-value input").GetAttribute("value").ShouldBe("25.00");
        host.FindAll(".field-max-discount").ShouldBeEmpty();
        host.Find(".save-promo-code").Click();

        host.WaitForAssertion(() => Api.Received(1).AdminUpdatePromoCodeAsync(
            code.Id,
            "\"9\"",
            Arg.Is<PromoCodeRequest>(r => r.Code == null && r.Value == 2500 && r.DiscountType == DiscountType.Fixed && r.MinSubtotal == 20000 && r.UsageLimitTotal == 500),
            Arg.Any<CancellationToken>()));
    }

    [Fact]
    public void PromoCodeEditor_DraftCodeIsEditable_AndCodeTakenIsShownOnTheField()
    {
        SignInWith(AdminPermissions.MarketingRead, AdminPermissions.MarketingWrite);
        var code = GivenCode(MarketingFakes.Code());
        Api.AdminUpdatePromoCodeAsync(code.Id, Arg.Any<string>(), Arg.Any<PromoCodeRequest>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(FakeApi.Problem(409, "pricing.code_taken", "كود الخصم مستخدم بالفعل"));
        var host = RenderCode(code.Id);
        host.WaitForAssertion(() => host.FindAll(".field-code input").Count.ShouldBe(1));

        host.Find(".field-code input").HasAttribute("disabled").ShouldBeFalse();
        host.Find(".field-code input").Change("winter");
        host.Find(".save-promo-code").Click();

        host.WaitForAssertion(() => TextOf(host).ShouldContain("كود الخصم مستخدم بالفعل"));
        Api.Received(1).AdminUpdatePromoCodeAsync(code.Id, "\"9\"", Arg.Is<PromoCodeRequest>(r => r.Code == "winter"), Arg.Any<CancellationToken>());
    }

    [Fact]
    public void PromoCodeEditor_CreateWithoutCode_LetsTheApiGenerateIt()
    {
        SignInWith(AdminPermissions.MarketingRead, AdminPermissions.MarketingWrite);
        var created = MarketingFakes.Code("K7M2QX9P");
        Api.AdminCreatePromoCodeAsync(Arg.Any<PromoCodeRequest>(), Arg.Any<CancellationToken>()).Returns(FakeApi.Versioned(created, "\"1\"", 201));
        var host = RenderCode(null);

        host.Find(".field-value input").Change("10");
        host.Find(".save-promo-code").Click();

        host.WaitForAssertion(() => Navigation.Uri.ShouldEndWith($"/promo-codes/{created.Id}"));
        Api.Received(1).AdminCreatePromoCodeAsync(Arg.Is<PromoCodeRequest>(r => r.Code == null && r.Value == 1000 && r.UsageLimitPerCustomer == 1), Arg.Any<CancellationToken>());
    }

    [Fact]
    public void PromoCodeEditor_Pause_CallsTheApi()
    {
        SignInWith(AdminPermissions.MarketingRead, AdminPermissions.MarketingPublish);
        var code = GivenCode(MarketingFakes.Code(status: MarketingStatus.Active));
        var host = RenderCode(code.Id);
        host.WaitForAssertion(() => host.FindAll(".action-pause").Count.ShouldBe(1));

        host.Find(".action-pause").Click();

        host.WaitForAssertion(() => Api.Received(1).AdminPausePromoCodeAsync(code.Id, Arg.Any<CancellationToken>()));
    }
}

/// <summary>P3 AC 21: marketing and settings navigation needs <c>marketing.read</c> / <c>settings.read</c>.</summary>
public sealed class MarketingNavigationTests : ComponentTestBase
{
    private string RenderLayout(params string[] policies)
    {
        var auth = AddAuthorization();
        auth.SetAuthorized("مدير التجربة");
        auth.SetPolicies(policies);
        return WebUtility.HtmlDecode(Render<MainLayout>(p => p.Add(l => l.Body, (RenderFragment)(b => b.AddContent(0, "content")))).Markup);
    }

    [Fact]
    public void MarketingRead_ShowsPromotionsAndCodes_ButNotSettings()
    {
        var markup = RenderLayout(AdminPermissions.MarketingReadPolicy);

        markup.ShouldContain("nav-promotions");
        markup.ShouldContain("nav-promo-codes");
        markup.ShouldContain("أكواد الخصم");
        markup.ShouldNotContain("nav-settings");
    }

    [Fact]
    public void SettingsRead_ShowsSettings_ButNotMarketing()
    {
        var markup = RenderLayout(AdminPermissions.SettingsReadPolicy);

        markup.ShouldContain("nav-settings");
        markup.ShouldNotContain("nav-promotions");
        markup.ShouldNotContain("nav-promo-codes");
    }
}

/// <summary>The URL <c>status</c> filter of A10/A11 matches the API: names only, case-insensitive.</summary>
public sealed class MarketingStatusFilterTests
{
    [Theory]
    [InlineData("Active", MarketingStatus.Active)]
    [InlineData(" paused ", MarketingStatus.Paused)]
    [InlineData("1", null)]
    [InlineData("live", null)]
    [InlineData(null, null)]
    public void Parse(string? value, MarketingStatus? expected) =>
        Zebda.Admin.Components.Shared.MarketingStatusFilter.Parse(value).ShouldBe(expected);
}

/// <summary>P3 AC 22: target picker per scope, product search through <c>AdminListProducts</c>, EGP input.</summary>
public sealed class PromotionTargetsTests : ComponentTestBase
{
    private IRenderedComponent<ProvidersHost> RenderPicker(PromotionScope scope, Action<IReadOnlyList<PromotionTarget>>? changed = null) =>
        Render<ProvidersHost>(p => p.AddChildContent<TargetPicker>(t => t
            .Add(x => x.Scope, scope)
            .Add(x => x.Categories, [CatalogFakes.Category("ألبان"), CatalogFakes.Category("جبن", depth: 2)])
            .Add(x => x.SelectedChanged, targets => changed?.Invoke(targets))));

    [Fact]
    public void CartScope_HasNoTargetPicker()
    {
        var host = RenderPicker(PromotionScope.Cart);

        host.FindAll(".target-categories").ShouldBeEmpty();
        host.FindAll(".target-product-search").ShouldBeEmpty();
    }

    [Fact]
    public void CategoryScope_ShowsTheCategorySelect_Only()
    {
        var host = RenderPicker(PromotionScope.Category);

        host.FindAll(".target-categories").Count.ShouldBe(1);
        host.FindAll(".target-product-search").ShouldBeEmpty();
        CategoryTreeView.Indented(CatalogFakes.Category("جبن", depth: 2)).ShouldBe("— جبن");
    }

    [Fact]
    public void ProductScope_SearchesThroughAdminListProducts_AndAddsTheChosenProduct()
    {
        var product = CatalogFakes.Row("جبنة بيضاء");
        Api.AdminListProductsAsync(Arg.Any<string?>(), Arg.Any<Guid?>(), Arg.Any<bool?>(), Arg.Any<bool?>(), Arg.Any<StockStatus?>(), Arg.Any<int?>(), Arg.Any<int?>(), Arg.Any<CancellationToken>())
            .Returns(CatalogFakes.Page(product));
        IReadOnlyList<PromotionTarget>? selected = null;
        var host = RenderPicker(PromotionScope.Product, targets => selected = targets);

        host.Find(".target-product-search input").Input("جبن");

        host.WaitForAssertion(
            () => Api.Received().AdminListProductsAsync("جبن", null, null, null, null, 1, 20, Arg.Any<CancellationToken>()),
            TimeSpan.FromSeconds(5));
        host.WaitForAssertion(() => host.FindAll(".mud-popover .mud-list-item").Count.ShouldBeGreaterThan(0), TimeSpan.FromSeconds(5));
        host.FindAll(".mud-popover .mud-list-item").First().Click();
        host.WaitForAssertion(() => selected.ShouldNotBeNull().Single().Id.ShouldBe(product.Id));
    }
}

/// <summary>P3 AC 22: fixed values are EGP with two decimals → piastres.</summary>
public sealed class MarketingFormTests
{
    [Fact]
    public void FixedValue_IsPiastres_AndMaxDiscountIsIgnored()
    {
        var problems = new Dictionary<string, string[]>();
        var form = new MarketingForm { DiscountType = DiscountType.Fixed, Value = "25.5", MaxDiscount = "10", StartsAt = "2026-12-12T10:00" };

        var values = form.Build(problems);

        problems.ShouldBeEmpty();
        values.Value.ShouldBe(2550);
        values.MaxDiscount.ShouldBeNull();
        values.StartsAt.ShouldBe(new DateTimeOffset(2026, 12, 12, 8, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public void Percent_RejectsZeroAndThreeDecimals_AndStartIsRequired()
    {
        var problems = new Dictionary<string, string[]>();

        new MarketingForm { Value = "0" }.Build(problems);
        problems["value"].ShouldBe([MarketingForm.PercentError]);
        problems["startsAt"].ShouldBe([MarketingForm.RequiredDate]);

        problems.Clear();
        new MarketingForm { Value = "12.555", StartsAt = "2026-12-12T10:00", MinSubtotal = "x" }.Build(problems);
        problems.Keys.ShouldBe(["value", "minSubtotal"], ignoreOrder: true);
    }
}
