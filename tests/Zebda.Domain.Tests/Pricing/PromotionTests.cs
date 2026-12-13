using Zebda.Domain.Common;
using Zebda.Domain.Pricing;

namespace Zebda.Domain.Tests.Pricing;

public class PromotionTests
{
    internal static readonly DateTimeOffset Now = new(2026, 12, 12, 10, 0, 0, TimeSpan.Zero);

    private static readonly Guid Admin = Guid.CreateVersion7();

    internal static PromotionValues Values(
        string name = "خصم ١٠٪ على الألبان",
        PromotionScope scope = PromotionScope.Category,
        Guid[]? targets = null,
        DiscountType type = DiscountType.Percent,
        long value = 1000,
        long? minSubtotal = null,
        long? maxDiscount = 5000,
        DateTimeOffset? startsAt = null,
        DateTimeOffset? endsAt = null,
        int priority = 10,
        bool stackable = true) =>
        new(name, scope, targets ?? (scope == PromotionScope.Cart ? [] : [Guid.CreateVersion7()]), type, value, minSubtotal, maxDiscount, startsAt ?? Now, endsAt, priority, stackable);

    private static Promotion Draft(PromotionValues? values = null) => Promotion.Create(values ?? Values(), Admin, Now).Value;

    [Fact]
    public void Create_StartsAsDraft_WithNormalisedName()
    {
        var promotion = Draft(Values(name: "  خصم   الألبان "));

        promotion.Status.ShouldBe(MarketingStatus.Draft);
        promotion.Name.ShouldBe("خصم الألبان");
        promotion.CreatedByAdminId.ShouldBe(Admin);
        promotion.CreatedAt.ShouldBe(Now);
        promotion.IsLive(Now).ShouldBeFalse();
    }

    public static TheoryData<PromotionValues, string> InvalidValues => new()
    {
        { Values(name: "خ"), "name" },
        { Values(name: new string('خ', 101)), "name" },
        { Values(scope: PromotionScope.Cart, targets: [Guid.CreateVersion7()]), "targetIds" },
        { Values(scope: PromotionScope.Product, targets: []), "targetIds" },
        { Values(targets: Enumerable.Range(0, 101).Select(_ => Guid.CreateVersion7()).ToArray()), "targetIds" },
        { Values(targets: [PricingTestData.Dairy, PricingTestData.Dairy]), "targetIds" },
        { Values(value: 0), "value" },
        { Values(value: 10_001), "value" },
        { Values(type: DiscountType.Fixed, value: 100_000_001, maxDiscount: null), "value" },
        { Values(type: (DiscountType)7, maxDiscount: null), "discountType" },
        { Values(minSubtotal: 0), "minSubtotal" },
        { Values(minSubtotal: 100_000_001), "minSubtotal" },
        { Values(type: DiscountType.Fixed, value: 500, maxDiscount: 100), "maxDiscount" },
        { Values(maxDiscount: 0), "maxDiscount" },
        { Values(maxDiscount: 100_000_001), "maxDiscount" },
        { Values(startsAt: default(DateTimeOffset)), "startsAt" },
        { Values(endsAt: Now), "endsAt" },
        { Values(priority: -1), "priority" },
        { Values(priority: 1001), "priority" },
    };

    [Theory]
    [MemberData(nameof(InvalidValues))]
    public void Create_RejectsEachFieldRule(PromotionValues values, string field)
    {
        var result = Promotion.Create(values, Admin, Now);

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("common.validation_failed");
        result.Error.FieldErrors!.Keys.ShouldContain(field);
    }

    [Fact]
    public void Create_AcceptsBoundaryValues()
    {
        Promotion.Create(Values(type: DiscountType.Fixed, value: 100_000_000, maxDiscount: null, minSubtotal: 100_000_000, priority: 1000), Admin, Now).IsSuccess.ShouldBeTrue();
        Promotion.Create(Values(value: 10_000, maxDiscount: 100_000_000, priority: 0, endsAt: Now.AddTicks(1)), Admin, Now).IsSuccess.ShouldBeTrue();
        Promotion.Create(Values(scope: PromotionScope.Cart), Admin, Now).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void Lifecycle_FollowsTheDocumentedTransitions()
    {
        var promotion = Draft();

        promotion.Pause(Now).Error.ShouldBe(PricingErrors.StatusTransitionInvalid);
        promotion.Activate(Now.AddMinutes(1)).Value.ShouldBeTrue();
        promotion.UpdatedAt.ShouldBe(Now.AddMinutes(1));
        promotion.Activate(Now).Value.ShouldBeFalse();
        promotion.Pause(Now).Value.ShouldBeTrue();
        promotion.Pause(Now).Value.ShouldBeFalse();
        promotion.Status.ShouldBe(MarketingStatus.Paused);
        promotion.Activate(Now).Value.ShouldBeTrue();
        promotion.End(Now).Value.ShouldBeTrue();
        promotion.End(Now).Value.ShouldBeFalse();
        promotion.Activate(Now).Error.ShouldBe(PricingErrors.StatusTransitionInvalid);
        promotion.Pause(Now).Error.ShouldBe(PricingErrors.StatusTransitionInvalid);
        promotion.Status.ShouldBe(MarketingStatus.Ended);
    }

    [Fact]
    public void End_IsAllowedFromDraft()
    {
        var promotion = Draft();

        promotion.End(Now).Value.ShouldBeTrue();
        promotion.Status.ShouldBe(MarketingStatus.Ended);
    }

    [Fact]
    public void IsLive_OnlyWhenActiveInsideTheWindow()
    {
        var promotion = Draft(Values(startsAt: Now, endsAt: Now.AddDays(1)));
        promotion.Activate(Now);

        promotion.IsLive(Now.AddTicks(-1)).ShouldBeFalse();
        promotion.IsLive(Now).ShouldBeTrue();
        promotion.IsLive(Now.AddDays(1).AddTicks(-1)).ShouldBeTrue();
        promotion.IsLive(Now.AddDays(1)).ShouldBeFalse();
        promotion.Pause(Now);
        promotion.IsLive(Now).ShouldBeFalse();
    }

    [Fact]
    public void IsLive_OpenEnd()
    {
        var promotion = Draft(Values(endsAt: null));
        promotion.Activate(Now);

        promotion.IsLive(Now.AddYears(10)).ShouldBeTrue();
    }

    [Fact]
    public void Update_ChangesFieldsUntilEnded()
    {
        var promotion = Draft();
        promotion.Activate(Now);
        var target = Guid.CreateVersion7();

        promotion.Update(Values(name: "عرض جديد", scope: PromotionScope.Product, targets: [target], type: DiscountType.Fixed, value: 2500, maxDiscount: null), Now.AddHours(1)).IsSuccess.ShouldBeTrue();

        promotion.Name.ShouldBe("عرض جديد");
        promotion.Scope.ShouldBe(PromotionScope.Product);
        promotion.TargetIds.ShouldBe([target]);
        promotion.UpdatedAt.ShouldBe(Now.AddHours(1));
        promotion.Update(Values(value: 0), Now).Error.FieldErrors!.Keys.ShouldContain("value");

        promotion.End(Now);
        promotion.Update(Values(), Now).Error.ShouldBe(PricingErrors.NotEditable);
    }

    [Fact]
    public void ToRule_CopiesTheEngineFields()
    {
        var values = Values(minSubtotal: 10_000, priority: 3, stackable: false);
        var promotion = Draft(values);

        var rule = promotion.ToRule();

        rule.ShouldBe(new PromotionRule(promotion.Id, values.Name, values.Scope, promotion.TargetIds, DiscountType.Percent, 1000, 10_000, 5000, 3, false));
    }
}
