using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Zebda.Application.Abstractions;
using Zebda.Application.Catalog.Contracts;
using Zebda.Application.Common;
using Zebda.Application.Common.Validation;
using Zebda.Application.Gamification;
using Zebda.Application.Gamification.Admin;
using Zebda.Application.Platform.Contracts;
using Zebda.Domain.Common;
using Zebda.Domain.Gamification;
using Zebda.Domain.Gamification.Campaigns;

namespace Zebda.Application.Tests.Gamification;

/// <summary>P5 B1: the checker's lookups, one read of settings and clock, and the order and mapping of errors.</summary>
public class AdminCampaignHandlerTests
{
    private const uint Version = 7;

    private static readonly DateTimeOffset Now = new(2026, 12, 23, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid AdminId = Guid.CreateVersion7();
    private static readonly Guid Known = Guid.CreateVersion7();

    private readonly CountingTime _time = new(Now);
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly IUnitOfWorkTransaction _transaction = Substitute.For<IUnitOfWorkTransaction>();
    private readonly ICampaignRepository _campaigns = Substitute.For<ICampaignRepository>();
    private readonly ICampaignAdminReader _reader = Substitute.For<ICampaignAdminReader>();
    private readonly ICatalogLookup _catalog = Substitute.For<ICatalogLookup>();
    private readonly IAppSettings _settings = Substitute.For<IAppSettings>();
    private readonly ICurrentActor _actor = Substitute.For<ICurrentActor>();
    private readonly GroupOrderCampaignType _type = new();

    public AdminCampaignHandlerTests()
    {
        var names = new Dictionary<Guid, string> { [Known] = "اسم" };
        _catalog.GetProductNamesAsync(default!, Ct).ReturnsForAnyArgs(names);
        _catalog.GetCategoryNamesAsync(default!, Ct).ReturnsForAnyArgs(names);
        _catalog.ImageExistsAsync(Known, Ct).Returns(true);
        _settings.GetDiscountCapAsync(Ct).Returns(new DiscountCapSettings(3000));
        _settings.GetDeliveryAsync(Ct).Returns(new DeliverySettings(2500, 50_000, 15_000));
        _unitOfWork.BeginTransactionAsync(Ct).Returns(_transaction);
        _reader.GetAsync(default, Ct).ReturnsForAnyArgs(new Versioned<AdminCampaignResponse>(null!, Version));
        _actor.Id.Returns(AdminId);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private CampaignChecker Checker => new(_type, _catalog, _settings);

    private static CampaignRules Rules(ParticipationRule rule = ParticipationRule.MinMemberSubtotal, Guid[]? products = null, Guid[]? categories = null, long topValue = 500) => new()
    {
        Version = 1,
        Participation = new() { Rule = rule, MinMemberSubtotal = 10_000, EligibleProductIds = products ?? [], EligibleCategoryIds = categories ?? [], MinEligibleQuantity = 1 },
        Eligibility = new() { Invitees = InviteeEligibility.AnyCustomer, MaxRewardedGroupsPerOrganiser = 3, PeriodDays = 30, MaxTimesSamePairRewarded = 2 },
        Group = new() { JoinWindowMinutes = 120, MaxMembers = 5, MaxMemberSubtotal = 100_000, MinQualifyingMembersToCheckout = 0 },
        OrganiserReward = new()
        {
            Kind = OrganiserRewardKind.Instant,
            ValueType = RewardValueType.Percent,
            Basis = RewardBasis.GroupSubtotal,
            Tiers = [new() { QualifyingMembers = 1, Value = topValue }],
            MaxAmount = 15_000,
            CreditExpiryDays = 90,
        },
        Stackable = true,
    };

    private static CampaignRequest Body(CampaignRules? rules = null) =>
        new("حملة", "عنوان", null, null, Now.AddDays(-1), Now.AddDays(30), 10, null, rules ?? Rules());

    private static CampaignRequest Bad(CampaignRules? rules = null) => Body(rules) with { Title = "x" };

    private Campaign Existing(CampaignStatus status, CampaignRequest? body = null)
    {
        var campaign = Campaign.Create(CampaignType.GroupOrder, (body ?? Body()).ToValues(), AdminId, Now.AddDays(-1));
        if (status is CampaignStatus.Active or CampaignStatus.Paused)
        {
            campaign.Activate(Now).Value.ShouldBeTrue();
        }

        if (status == CampaignStatus.Paused)
        {
            campaign.Pause(Now);
        }
        else if (status == CampaignStatus.Ended)
        {
            campaign.End(Now);
        }

        _campaigns.GetByIdAsync(campaign.Id, Ct).Returns(campaign);
        _campaigns.GetForUpdateAsync(campaign.Id, Ct).Returns(campaign);
        return campaign;
    }

    private Task<Result<Versioned<AdminCampaignResponse>>> CreateAsync(CampaignRequest body) =>
        new CreateCampaignHandler(_unitOfWork, _campaigns, Checker, _type, _reader, _actor, _time).HandleAsync(body, Ct);

    private Task<Result<Versioned<AdminCampaignResponse>>> UpdateAsync(Guid id, CampaignRequest body) =>
        new UpdateCampaignHandler(_unitOfWork, _campaigns, Checker, _reader, _time).HandleAsync(new(id, Version, body), Ct);

    private Task<Result> SetStatusAsync(Guid id, CampaignAction action) =>
        new SetCampaignStatusHandler(_unitOfWork, _campaigns, _time).HandleAsync(new(id, action), Ct);

    private Task<CampaignValidationResponse> ValidateAsync(CampaignRequest body) =>
        new ValidateCampaignHandler(Checker, _type, _time).HandleAsync(new(body), Ct);

    [Fact]
    public async Task Create_SavesADraftOfTheActor_AndReadsSettingsAndClockOnce()
    {
        Campaign? added = null;
        _campaigns.Add(Arg.Do<Campaign>(c => added = c));

        (await CreateAsync(Body() with { Name = "  حملة   الشتاء " })).Value.Version.ShouldBe(Version);

        added!.Name.ShouldBe("حملة الشتاء");
        added.CreatedByAdminId.ShouldBe(AdminId);
        added.CreatedAt.ShouldBe(Now);
        await _unitOfWork.Received(1).SaveChangesAsync(Ct);
        await _settings.Received(1).GetDiscountCapAsync(Ct);
        await _settings.Received(1).GetDeliveryAsync(Ct);
        _time.Reads.ShouldBe(1);
    }

    [Fact]
    public async Task Create_WithErrors_ReportsAllOfThem_AndSavesNothing()
    {
        var unknown = Guid.CreateVersion7();
        var body = Bad(Rules(ParticipationRule.EligibleProducts, [Known, unknown], [unknown], topValue: 3001)) with { BannerImageId = unknown };

        var error = (await CreateAsync(body)).Error;

        error.Code.ShouldBe("common.validation_failed");
        error.FieldErrors!.Select(e => (e.Key, e.Value.Single())).ShouldBe(
            [
                ("title", "عنوان الحملة يجب أن يكون بين 2 و80 حرف"),
                ("bannerImageId", "الصورة غير موجودة"),
                ("rules.organiserReward.tiers[0].value", "النسبة أكبر من سقف الخصومات الحالي (30%)"),
                ("rules.participation.eligibleProductIds", "منتج غير موجود"),
                ("rules.participation.eligibleCategoryIds", "قسم غير موجود"),
            ],
            ignoreOrder: true);
        _campaigns.DidNotReceive().Add(Arg.Any<Campaign>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Ct);

        // The same body gives the same errors in validate.
        (await ValidateAsync(body)).Errors.Select(e => (e.Key, string.Join('|', e.Value))).ShouldBe(error.FieldErrors!.Select(e => (e.Key, string.Join('|', e.Value))));
    }

    [Fact]
    public async Task Checker_LooksUpOnlyListsThatMayBeUsed()
    {
        (await CreateAsync(Body(Rules(ParticipationRule.EligibleProducts, [Known], [Known])) with { BannerImageId = Known })).IsSuccess.ShouldBeTrue();
        await _catalog.Received(1).GetProductNamesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Ct);
        await _catalog.Received(1).GetCategoryNamesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Ct);
        _catalog.ClearReceivedCalls();

        var many = Enumerable.Range(0, 101).Select(_ => Guid.CreateVersion7()).ToArray();
        foreach (var rules in new[]
        {
            Rules(products: [Known]),
            Rules(ParticipationRule.EligibleProducts, many, many),
            Rules(ParticipationRule.EligibleProducts, [Known]) with { Version = 2 },
            Rules() with { Participation = null! },
        })
        {
            (await CreateAsync(Body(rules))).IsFailure.ShouldBeTrue();
        }

        _catalog.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task Validate_WarnsAndSummarises_OrLeavesTheSummaryOut()
    {
        var valid = await ValidateAsync(Body(Rules(topValue: 2500)));
        valid.Errors.ShouldBeEmpty();
        valid.Warnings.Count.ShouldBe(1);
        valid.Summary.ShouldBe(_type.Summarise(Rules(topValue: 2500)));
        _time.Reads.ShouldBe(1);

        // An error outside the rules leaves the summary; any error under them removes it.
        (await ValidateAsync(Bad())).Summary.ShouldNotBeNull();
        (await ValidateAsync(Body(Rules(ParticipationRule.EligibleProducts, [Guid.CreateVersion7()])))).Summary.ShouldBeNull();
        var missing = await ValidateAsync(Body() with { Rules = null });
        missing.Errors.ShouldContainKey("rules");
        missing.Summary.ShouldBeNull();
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Ct);
    }

    /// <summary>The rules themselves are fine, so their warnings are still useful next to the error.</summary>
    [Theory]
    [InlineData("rules.participation.eligibleProductIds")]
    [InlineData("rules.participation.eligibleCategoryIds")]
    public async Task Validate_StillWarns_WhenOnlyAProductOrCategoryIsUnknown(string field)
    {
        Guid[] unknown = [Guid.CreateVersion7()];
        var isProduct = field.EndsWith("ProductIds", StringComparison.Ordinal);

        var result = await ValidateAsync(Body(Rules(ParticipationRule.EligibleProducts, isProduct ? unknown : [Known], isProduct ? [Known] : unknown, topValue: 2500)));

        result.Errors.Keys.ShouldBe([field]);
        result.Warnings.ShouldHaveSingleItem().ShouldContain("سقف الخصومات (30%)");
    }

    [Fact]
    public async Task Update_ChecksInTheDocumentedOrder()
    {
        (await UpdateAsync(Guid.CreateVersion7(), Body() with { Rules = null })).Error.ShouldBe(GamificationErrors.NotFound);

        // Missing rules come before the locked state, the locked state before field errors.
        var ended = Existing(CampaignStatus.Ended);
        (await UpdateAsync(ended.Id, Bad() with { Rules = null })).Error.FieldErrors!.Keys.ShouldBe(["rules"]);
        (await UpdateAsync(ended.Id, Bad())).Error.ShouldBe(GamificationErrors.CampaignNotEditable);
        var active = Existing(CampaignStatus.Active);
        (await UpdateAsync(active.Id, Bad() with { Priority = 11 })).Error.ShouldBe(GamificationErrors.CampaignNotEditable);

        // Field errors come before a stale version.
        _unitOfWork.SaveChangesAsync(Ct).ThrowsAsync(new ConcurrencyConflictException());
        (await UpdateAsync(active.Id, Bad())).Error.FieldErrors!.Keys.ShouldBe(["title"]);
        (await UpdateAsync(active.Id, Body())).Error.ShouldBe(GamificationErrors.PreconditionFailed);
        _campaigns.Received(1).SetExpectedVersion(active, Version);
    }

    [Theory]
    [InlineData(CampaignStatus.Draft, false)]
    [InlineData(CampaignStatus.Active, true)]
    [InlineData(CampaignStatus.Paused, true)]
    public async Task Update_AfterALoweredCap_IsBlockedOnlyWhileTheRulesAreOpen(CampaignStatus status, bool succeeds)
    {
        var campaign = Existing(status);
        _settings.GetDiscountCapAsync(Ct).Returns(new DiscountCapSettings(499));

        var result = await UpdateAsync(campaign.Id, Body() with { EndsAt = Now.AddMinutes(1) });

        result.IsSuccess.ShouldBe(succeeds);
        _time.Reads.ShouldBe(1);
        campaign.EndsAt.ShouldBe(succeeds ? Now.AddMinutes(1) : Now.AddDays(30));
    }

    [Fact]
    public async Task Update_OfAnActiveCampaign_StillChecksTheOpenFields()
    {
        var campaign = Existing(CampaignStatus.Active);

        var error = (await UpdateAsync(campaign.Id, Body() with { EndsAt = Now, BannerImageId = Guid.CreateVersion7(), BudgetLimit = 0 })).Error;

        error.FieldErrors!.Keys.ShouldBe(["endsAt", "bannerImageId", "budgetLimit"], ignoreOrder: true);
    }

    [Fact]
    public async Task SetStatus_LocksInsideATransaction_AndSavesOnlyAChange()
    {
        var campaign = Existing(CampaignStatus.Active);

        (await SetStatusAsync(campaign.Id, CampaignAction.Pause)).IsSuccess.ShouldBeTrue();

        campaign.Status.ShouldBe(CampaignStatus.Paused);
        _time.Reads.ShouldBe(1);
        Received.InOrder(() =>
        {
            _unitOfWork.BeginTransactionAsync(Ct);
            _campaigns.GetForUpdateAsync(campaign.Id, Ct);
            _unitOfWork.SaveChangesAsync(Ct);
            _transaction.CommitAsync(Ct);
        });

        (await SetStatusAsync(campaign.Id, CampaignAction.Pause)).IsSuccess.ShouldBeTrue();
        await _unitOfWork.Received(1).SaveChangesAsync(Ct);

        (await SetStatusAsync(campaign.Id, CampaignAction.Activate)).Error.ShouldBe(GamificationErrors.CampaignStatusTransitionInvalid);
        (await SetStatusAsync(campaign.Id, CampaignAction.Resume)).IsSuccess.ShouldBeTrue();
        (await SetStatusAsync(campaign.Id, CampaignAction.End)).IsSuccess.ShouldBeTrue();
        campaign.Status.ShouldBe(CampaignStatus.Ended);
        (await SetStatusAsync(Guid.CreateVersion7(), CampaignAction.End)).Error.ShouldBe(GamificationErrors.NotFound);
    }

    [Fact]
    public async Task Get_UnknownCampaign_IsNotFound()
    {
        _reader.GetAsync(default, Ct).ReturnsForAnyArgs((Versioned<AdminCampaignResponse>?)null);

        (await new AdminGetCampaignHandler(_reader).HandleAsync(new(Guid.CreateVersion7()), Ct)).Error.ShouldBe(GamificationErrors.NotFound);
    }

    [Theory]
    [InlineData(null, null, 1, 20, null)]
    [InlineData("شتاء", " scheduled ", 1, 100, null)]
    [InlineData("a\0b", null, 1, 20, "Q")]
    [InlineData(null, "2", 1, 20, "Status")]
    [InlineData(null, "Live", 1, 20, "Status")]
    [InlineData(null, null, 0, 20, "Page")]
    [InlineData(null, null, 1, 101, "PageSize")]
    public void ListQuery_IsValidated(string? q, string? status, int page, int pageSize, string? property)
    {
        var errors = new AdminListCampaignsQueryValidator().Validate(new AdminListCampaignsQuery(q, status, page, pageSize)).Errors;

        errors.Select(e => e.PropertyName).ShouldBe(property is null ? [] : [property]);
    }

    /// <summary>The domain cannot see the Application constant, so it has its own copy.</summary>
    [Fact]
    public void InvalidCharacterText_IsTheSharedOne() => CampaignFields.InvalidCharacter.ShouldBe(FreeTextRules.InvalidCharacter);

    private sealed class CountingTime(DateTimeOffset now) : FakeTimeProvider(now)
    {
        public int Reads { get; private set; }

        public override DateTimeOffset GetUtcNow()
        {
            Reads++;
            return base.GetUtcNow();
        }
    }
}
