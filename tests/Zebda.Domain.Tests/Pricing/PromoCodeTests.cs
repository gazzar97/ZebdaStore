using Zebda.Domain.Pricing;
using static Zebda.Domain.Tests.Pricing.PromotionTests;

namespace Zebda.Domain.Tests.Pricing;

public class PromoCodeTests
{
    private static readonly Guid Admin = Guid.CreateVersion7();

    internal static PromoCodeValues Values(
        string? code = "zebda10",
        DiscountType type = DiscountType.Percent,
        long value = 1000,
        long? minSubtotal = 20_000,
        long? maxDiscount = 3000,
        int? usageLimitTotal = 500,
        int usageLimitPerCustomer = 1,
        bool newCustomersOnly = true,
        DateTimeOffset? startsAt = null,
        DateTimeOffset? endsAt = null,
        bool stackable = false) =>
        new(code, type, value, minSubtotal, maxDiscount, usageLimitTotal, usageLimitPerCustomer, newCustomersOnly, startsAt ?? Now, endsAt, stackable);

    private static PromoCode Draft(PromoCodeValues? values = null) =>
        PromoCode.Create(values ?? Values(), (values ?? Values()).Code ?? "GENERATED", Admin, Now).Value;

    [Fact]
    public void Create_StoresTheNormalisedCode_AsDraft()
    {
        var code = Draft();

        code.Code.ShouldBe("ZEBDA10");
        code.Status.ShouldBe(MarketingStatus.Draft);
        code.TimesRedeemed.ShouldBe(0);
        code.UsageLimitPerCustomer.ShouldBe(1);
        code.NewCustomersOnly.ShouldBeTrue();
        code.CreatedByAdminId.ShouldBe(Admin);
        code.IsLive(Now).ShouldBeFalse();
        code.ToRule().ShouldBe(new PromoCodeRule(code.Id, "ZEBDA10", DiscountType.Percent, 1000, 20_000, 3000, false));
    }

    public static TheoryData<PromoCodeValues, string> InvalidValues => new()
    {
        { Values(code: "AB"), "code" },
        { Values(code: "ZEBDA-10"), "code" },
        { Values(usageLimitPerCustomer: 0), "usageLimitPerCustomer" },
        { Values(usageLimitPerCustomer: 101), "usageLimitPerCustomer" },
        { Values(usageLimitTotal: 0), "usageLimitTotal" },
        { Values(usageLimitTotal: 1_000_001), "usageLimitTotal" },
        { Values(type: DiscountType.Fixed, maxDiscount: 10), "maxDiscount" },
        { Values(endsAt: Now.AddDays(-1)), "endsAt" },
        { Values(value: 10_001), "value" },
    };

    [Theory]
    [MemberData(nameof(InvalidValues))]
    public void Create_RejectsEachFieldRule(PromoCodeValues values, string field)
    {
        var result = PromoCode.Create(values, values.Code ?? "VALID", Admin, Now);

        result.Error.FieldErrors!.Keys.ShouldContain(field);
    }

    [Fact]
    public void Update_CodeChangesOnlyWhileDraft()
    {
        var code = Draft();

        code.Update(Values(code: "new2026"), Now.AddMinutes(1)).IsSuccess.ShouldBeTrue();
        code.Code.ShouldBe("NEW2026");

        code.Activate(Now).Value.ShouldBeTrue();
        code.Update(Values(code: "OTHER1"), Now).Error.ShouldBe(PricingErrors.NotEditable);
        code.Update(Values(code: "new2026", value: 1500), Now).IsSuccess.ShouldBeTrue();
        code.Value.ShouldBe(1500);
        code.Update(Values(code: null, value: 1200), Now).IsSuccess.ShouldBeTrue();
        code.Code.ShouldBe("NEW2026");
        code.Value.ShouldBe(1200);
        code.ChangeCode("OTHER1", Now).Error.ShouldBe(PricingErrors.NotEditable);
    }

    [Fact]
    public void Update_IsRejectedWhenEndedOrInvalid()
    {
        var code = Draft();

        code.Update(Values(usageLimitPerCustomer: 0), Now).Error.FieldErrors!.Keys.ShouldContain("usageLimitPerCustomer");
        code.ChangeCode("AB", Now).Error.FieldErrors!.Keys.ShouldBe(["code"]);
        code.End(Now).Value.ShouldBeTrue();
        code.Update(Values(), Now).Error.ShouldBe(PricingErrors.NotEditable);
    }

    [Fact]
    public void Lifecycle_And_IsLive()
    {
        var code = Draft(Values(startsAt: Now, endsAt: Now.AddDays(2)));

        code.Pause(Now).Error.ShouldBe(PricingErrors.StatusTransitionInvalid);
        code.Activate(Now).Value.ShouldBeTrue();
        code.IsLive(Now).ShouldBeTrue();
        code.IsLive(Now.AddDays(2)).ShouldBeFalse();
        code.Pause(Now).Value.ShouldBeTrue();
        code.IsLive(Now).ShouldBeFalse();
        code.End(Now).Value.ShouldBeTrue();
        code.Activate(Now).Error.ShouldBe(PricingErrors.StatusTransitionInvalid);
    }

    [Fact]
    public void Redemption_StartsApplied()
    {
        var redemption = PromoCodeRedemption.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), 500, Now);

        redemption.Status.ShouldBe(PromoCodeRedemptionStatus.Applied);
        redemption.Amount.ShouldBe(500);
        Should.Throw<ArgumentOutOfRangeException>(() => PromoCodeRedemption.Create(Guid.Empty, Guid.Empty, Guid.Empty, 0, Now));
    }
}
