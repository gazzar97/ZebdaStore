using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Zebda.Application.Abstractions;
using Zebda.Application.Catalog.Contracts;
using Zebda.Application.Common;
using Zebda.Application.Pricing;
using Zebda.Application.Pricing.Admin;
using Zebda.Domain.Pricing;

namespace Zebda.Application.Tests.Pricing;

public sealed class AdminPricingHandlerTests
{
    private static readonly Guid AdminId = Guid.CreateVersion7();
    private static readonly DateTimeOffset Now = new(2026, 12, 12, 10, 0, 0, TimeSpan.Zero);

    private readonly FakeTimeProvider _time = new(Now);
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly IPromotionRepository _promotions = Substitute.For<IPromotionRepository>();
    private readonly IPromoCodeRepository _codes = Substitute.For<IPromoCodeRepository>();
    private readonly ICatalogLookup _catalog = Substitute.For<ICatalogLookup>();
    private readonly IPricingAdminReader _reader = Substitute.For<IPricingAdminReader>();
    private readonly IPromoCodeGenerator _generator = Substitute.For<IPromoCodeGenerator>();
    private readonly ICurrentActor _actor = Substitute.For<ICurrentActor>();

    public AdminPricingHandlerTests()
    {
        _actor.Id.Returns(AdminId);
        _reader.GetPromoCodeAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(new Versioned<PromoCodeResponse>(null!, 7));
        _reader.GetPromotionAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(new Versioned<PromotionResponse>(null!, 7));
    }

    private static PromotionRequest PromotionBody(PromotionScope scope = PromotionScope.Product, params Guid[] targets) =>
        new("عرض", scope, targets, DiscountType.Percent, 1000, null, null, Now, null, 0, true);

    private static PromoCodeRequest CodeBody(string? code = null) =>
        new(code, DiscountType.Fixed, 500, null, null, null, 1, false, Now, null, true);

    private CreatePromoCodeHandler CreateCode() => new(_unitOfWork, _codes, _generator, _reader, _actor, _time);

    [Fact]
    public async Task CreatePromoCode_GivenCode_IsNormalisedAndSaved()
    {
        PromoCode? added = null;
        _codes.Add(Arg.Do<PromoCode>(c => added = c));

        var result = await CreateCode().HandleAsync(CodeBody(" save٥ "), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        added!.Code.ShouldBe("SAVE5");
        added.Status.ShouldBe(MarketingStatus.Draft);
        await _codes.Received(1).CodeExistsAsync("SAVE5", null, Arg.Any<CancellationToken>());
        _generator.DidNotReceive().Generate();
    }

    [Fact]
    public async Task CreatePromoCode_TakenCode_IsCodeTaken()
    {
        _codes.CodeExistsAsync("SAVE5", null, Arg.Any<CancellationToken>()).Returns(true);

        var result = await CreateCode().HandleAsync(CodeBody("save5"), TestContext.Current.CancellationToken);

        result.Error.ShouldBe(PricingErrors.CodeTaken);
        _codes.DidNotReceive().Add(Arg.Any<PromoCode>());
    }

    [Fact]
    public async Task CreatePromoCode_InvalidCode_IsAFieldError()
    {
        var result = await CreateCode().HandleAsync(CodeBody("ab"), TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldNotBe(PricingErrors.CodeTaken.Code);
        await _codes.DidNotReceive().CodeExistsAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreatePromoCode_WithoutCode_RetriesTheGeneratorOnCollision()
    {
        _generator.Generate().Returns("AAAAAAAA", "BBBBBBBB");
        _codes.CodeExistsAsync("AAAAAAAA", null, Arg.Any<CancellationToken>()).Returns(true);
        PromoCode? added = null;
        _codes.Add(Arg.Do<PromoCode>(c => added = c));

        var result = await CreateCode().HandleAsync(CodeBody(), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        added!.Code.ShouldBe("BBBBBBBB");
    }

    [Fact]
    public async Task CreatePromoCode_GeneratorExhausted_IsCodeTaken()
    {
        _generator.Generate().Returns("AAAAAAAA");
        _codes.CodeExistsAsync("AAAAAAAA", null, Arg.Any<CancellationToken>()).Returns(true);

        var result = await CreateCode().HandleAsync(CodeBody(), TestContext.Current.CancellationToken);

        result.Error.ShouldBe(PricingErrors.CodeTaken);
        _generator.Received(CreatePromoCodeHandler.MaxGenerationAttempts).Generate();
    }

    [Fact]
    public async Task CreatePromoCode_UniqueRaceOnSave_IsCodeTaken()
    {
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(new ConstraintViolationException(ConstraintViolationKind.Unique, PricingConstraints.PromoCodeCode, new InvalidOperationException()));

        var result = await CreateCode().HandleAsync(CodeBody("SAVE5"), TestContext.Current.CancellationToken);

        result.Error.ShouldBe(PricingErrors.CodeTaken);
    }

    [Fact]
    public async Task UpdatePromoCode_StaleVersion_IsPreconditionFailed()
    {
        var code = PromoCode.Create(CodeBody().ToValues(), "SAVE5", AdminId, Now).Value;
        _codes.GetByIdAsync(code.Id, Arg.Any<CancellationToken>()).Returns(code);
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new ConcurrencyConflictException());

        var result = await new UpdatePromoCodeHandler(_unitOfWork, _codes, _reader, _time)
            .HandleAsync(new UpdatePromoCodeCommand(code.Id, 3, CodeBody()), TestContext.Current.CancellationToken);

        result.Error.ShouldBe(PricingErrors.PreconditionFailed);
        _codes.Received(1).SetExpectedVersion(code, 3);
    }

    [Fact]
    public async Task UpdatePromoCode_RenameToATakenCode_InDraft_IsCodeTaken()
    {
        var code = PromoCode.Create(CodeBody().ToValues(), "SAVE5", AdminId, Now).Value;
        _codes.GetByIdAsync(code.Id, Arg.Any<CancellationToken>()).Returns(code);
        _codes.CodeExistsAsync("OTHER", code.Id, Arg.Any<CancellationToken>()).Returns(true);

        var result = await new UpdatePromoCodeHandler(_unitOfWork, _codes, _reader, _time)
            .HandleAsync(new UpdatePromoCodeCommand(code.Id, 3, CodeBody("other")), TestContext.Current.CancellationToken);

        result.Error.ShouldBe(PricingErrors.CodeTaken);
    }

    [Fact]
    public async Task UpdatePromoCode_Unknown_IsNotFound()
    {
        var result = await new UpdatePromoCodeHandler(_unitOfWork, _codes, _reader, _time)
            .HandleAsync(new UpdatePromoCodeCommand(Guid.CreateVersion7(), 3, CodeBody()), TestContext.Current.CancellationToken);

        result.Error.ShouldBe(PricingErrors.NotFound);
    }

    [Fact]
    public async Task CreatePromotion_UnknownTargets_IsAFieldErrorOnTargetIds()
    {
        var known = Guid.CreateVersion7();
        _catalog.GetProductNamesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, string> { [known] = "منتج" });

        var result = await new CreatePromotionHandler(_unitOfWork, _promotions, _catalog, _reader, _actor, _time)
            .HandleAsync(PromotionBody(PromotionScope.Product, known, Guid.CreateVersion7()), TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe(PricingErrors.Fields([]).Code);
        _promotions.DidNotReceive().Add(Arg.Any<Promotion>());
    }

    [Fact]
    public async Task CreatePromotion_KnownCategories_IsSaved()
    {
        var category = Guid.CreateVersion7();
        _catalog.GetCategoryNamesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, string> { [category] = "ألبان" });

        var result = await new CreatePromotionHandler(_unitOfWork, _promotions, _catalog, _reader, _actor, _time)
            .HandleAsync(PromotionBody(PromotionScope.Category, category), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        _promotions.Received(1).Add(Arg.Is<Promotion>(p => p.Status == MarketingStatus.Draft));
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdatePromotion_Ended_IsNotEditable()
    {
        var promotion = Promotion.Create(PromotionBody(PromotionScope.Cart).ToValues(), AdminId, Now).Value;
        promotion.End(Now).IsSuccess.ShouldBeTrue();
        _promotions.GetByIdAsync(promotion.Id, Arg.Any<CancellationToken>()).Returns(promotion);

        var result = await new UpdatePromotionHandler(_unitOfWork, _promotions, _catalog, _reader, _time)
            .HandleAsync(new UpdatePromotionCommand(promotion.Id, 1, PromotionBody(PromotionScope.Cart)), TestContext.Current.CancellationToken);

        result.Error.ShouldBe(PricingErrors.NotEditable);
    }

    [Theory]
    [InlineData(MarketingAction.Activate, MarketingStatus.Active)]
    [InlineData(MarketingAction.End, MarketingStatus.Ended)]
    public async Task SetPromotionStatus_ChangesAndSaves(MarketingAction action, MarketingStatus expected)
    {
        var promotion = Promotion.Create(PromotionBody(PromotionScope.Cart).ToValues(), AdminId, Now).Value;
        _promotions.GetByIdAsync(promotion.Id, Arg.Any<CancellationToken>()).Returns(promotion);

        var result = await new SetPromotionStatusHandler(_unitOfWork, _promotions, _time)
            .HandleAsync(new SetPromotionStatusCommand(promotion.Id, action), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        promotion.Status.ShouldBe(expected);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SetPromotionStatus_InvalidTransition_IsAnError_AndUnknownIsNotFound()
    {
        var promotion = Promotion.Create(PromotionBody(PromotionScope.Cart).ToValues(), AdminId, Now).Value;
        _promotions.GetByIdAsync(promotion.Id, Arg.Any<CancellationToken>()).Returns(promotion);
        var handler = new SetPromotionStatusHandler(_unitOfWork, _promotions, _time);

        (await handler.HandleAsync(new SetPromotionStatusCommand(promotion.Id, MarketingAction.Pause), TestContext.Current.CancellationToken))
            .Error.ShouldBe(PricingErrors.StatusTransitionInvalid);
        (await handler.HandleAsync(new SetPromotionStatusCommand(Guid.CreateVersion7(), MarketingAction.Pause), TestContext.Current.CancellationToken))
            .Error.ShouldBe(PricingErrors.NotFound);
    }

    [Fact]
    public async Task SetPromoCodeStatus_RepeatedState_IsANoOp()
    {
        var code = PromoCode.Create(CodeBody().ToValues(), "SAVE5", AdminId, Now).Value;
        code.Activate(Now).IsSuccess.ShouldBeTrue();
        _codes.GetByIdAsync(code.Id, Arg.Any<CancellationToken>()).Returns(code);

        var result = await new SetPromoCodeStatusHandler(_unitOfWork, _codes, _time)
            .HandleAsync(new SetPromoCodeStatusCommand(code.Id, MarketingAction.Activate), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public void PromoCodeGenerator_UsesTheUnambiguousAlphabet()
    {
        var generator = new PromoCodeGenerator();
        var codes = Enumerable.Range(0, 200).Select(_ => generator.Generate()).ToList();

        codes.ShouldAllBe(c => c.Length == PromoCodeFormat.GeneratedLength);
        codes.ShouldAllBe(c => c.All(ch => PromoCodeFormat.GeneratedAlphabet.Contains(ch)));
        codes.ShouldAllBe(c => PromoCodeFormat.Normalize(c) == c);
        codes.Distinct().Count().ShouldBeGreaterThan(190);
    }

    [Theory]
    [InlineData(null, true, null)]
    [InlineData("", true, null)]
    [InlineData(" active ", true, MarketingStatus.Active)]
    [InlineData("ENDED", true, MarketingStatus.Ended)]
    [InlineData("1", false, null)]
    [InlineData("Live", false, null)]
    public void MarketingStatusFilter_AcceptsNamesOnly(string? value, bool valid, MarketingStatus? expected)
    {
        MarketingStatusFilter.TryParse(value, out var status).ShouldBe(valid);
        status.ShouldBe(expected);
    }

    [Fact]
    public void ListValidators_RejectBadStatusPagingAndLongQuery()
    {
        var promotions = new AdminListPromotionsQueryValidator();
        promotions.Validate(new AdminListPromotionsQuery()).IsValid.ShouldBeTrue();
        promotions.Validate(new AdminListPromotionsQuery(Status: "x")).Errors.Single().ErrorMessage.ShouldBe("الحالة يجب أن تكون مسودة أو نشط أو موقوف أو منتهي");
        promotions.Validate(new AdminListPromotionsQuery(Page: 0)).IsValid.ShouldBeFalse();
        promotions.Validate(new AdminListPromotionsQuery(PageSize: 0)).IsValid.ShouldBeFalse();
        promotions.Validate(new AdminListPromotionsQuery(new string('a', 101))).IsValid.ShouldBeFalse();

        var codes = new AdminListPromoCodesQueryValidator();
        codes.Validate(new AdminListPromoCodesQuery("SAV", "Draft")).IsValid.ShouldBeTrue();
        codes.Validate(new AdminListPromoCodesQuery(Status: "7")).IsValid.ShouldBeFalse();
    }

    [Fact]
    public void RequestValidators_ReportFieldNames()
    {
        var promotion = new PromotionRequestValidator().Validate(PromotionBody(PromotionScope.Product) with { Name = "x", Priority = -1 });
        promotion.Errors.Select(e => e.PropertyName).ShouldBe(["name", "targetIds", "priority"], ignoreOrder: true);

        var code = new PromoCodeRequestValidator().Validate(CodeBody("a") with { UsageLimitPerCustomer = 0, Value = 0 });
        code.Errors.Select(e => e.PropertyName).ShouldBe(["code", "usageLimitPerCustomer", "value"], ignoreOrder: true);

        new PromoCodeRequestValidator().Validate(CodeBody()).IsValid.ShouldBeTrue();
    }
}
