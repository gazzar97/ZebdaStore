using Zebda.Domain.Gamification;
using Zebda.Domain.Gamification.Campaigns;
using static Zebda.Domain.Tests.Gamification.CampaignTestData;

namespace Zebda.Domain.Tests.Gamification;

/// <summary>P5 B1 AC 8: what may change in each status (08 §3.3).</summary>
public class CampaignEditingTests
{
    private static readonly CampaignValues Other = new(
        "اسم آخر", "عنوان آخر", "وصف آخر", Guid.CreateVersion7(), Now.AddDays(3), Now.AddDays(60), 20, 5_000_000, Golden2());

    private static CampaignValues ValuesOf(Campaign c) =>
        new(c.Name, c.Title, c.Description, c.BannerImageId, c.StartsAt, c.EndsAt, c.Priority, c.BudgetLimit, c.Rules);

    [Fact]
    public void Create_IsADraft()
    {
        var admin = Guid.CreateVersion7();

        var campaign = Campaign.Create(CampaignType.GroupOrder, Other, admin, Now);

        ValuesOf(campaign).ShouldBe(Other);
        campaign.Type.ShouldBe(CampaignType.GroupOrder);
        campaign.Status.ShouldBe(CampaignStatus.Draft);
        campaign.RulesVersion.ShouldBe(1);
        campaign.RewardCostCommitted.ShouldBe(0);
        campaign.PausedByBudget.ShouldBeFalse();
        campaign.CreatedByAdminId.ShouldBe(admin);
        campaign.CreatedAt.ShouldBe(Now);
        campaign.UpdatedAt.ShouldBe(Now);
    }

    [Theory]
    [InlineData(CampaignStatus.Draft)]
    [InlineData(CampaignStatus.Scheduled)]
    public void BeforeTheStart_EverythingChanges_ButNeverTheStatus(CampaignStatus status)
    {
        var campaign = In(status);

        campaign.HasOpenRules.ShouldBeTrue();
        campaign.Update(Other with { StartsAt = Now.AddDays(-5) }, Now).IsSuccess.ShouldBeTrue();

        ValuesOf(campaign).ShouldBe(Other with { StartsAt = Now.AddDays(-5) });
        campaign.Status.ShouldBe(status);
        campaign.UpdatedAt.ShouldBe(Now);
    }

    [Theory]
    [InlineData(CampaignStatus.Active)]
    [InlineData(CampaignStatus.Paused)]
    public void AfterTheStart_FiveFieldsChange_AndEachLockedFieldIsRefused(CampaignStatus status)
    {
        foreach (var edit in new Func<CampaignValues, CampaignValues>[]
        {
            v => v with { Title = Other.Title },
            v => v with { Description = Other.Description },
            v => v with { BannerImageId = Other.BannerImageId },
            v => v with { EndsAt = Now.AddMinutes(5) },
            v => v with { BudgetLimit = Other.BudgetLimit },
        })
        {
            var campaign = In(status);
            campaign.HasOpenRules.ShouldBeFalse();
            // A copy of the rules with new lists is still the same value.
            var values = edit(ValuesOf(campaign) with { Rules = Example() });
            values.ShouldNotBe(ValuesOf(campaign));

            campaign.Update(values, Now).IsSuccess.ShouldBeTrue();

            ValuesOf(campaign).ShouldBe(values);
            campaign.Status.ShouldBe(status);
        }

        foreach (var edit in new Func<CampaignValues, CampaignValues>[]
        {
            v => v with { Name = Other.Name },
            v => v with { StartsAt = v.StartsAt + Microsecond },
            v => v with { Priority = Other.Priority },
            v => v with { Rules = v.Rules!.Reward(r => r with { Tiers = [Tier(1, 500), Tier(2, 800), Tier(4, 1201)] }) },
            v => v with { Rules = v.Rules! with { Participation = null! } },
            v => v with { Rules = null },
        })
        {
            var campaign = In(status);
            var before = ValuesOf(campaign);

            campaign.Update(edit(before) with { Title = Other.Title }, Now).Error.ShouldBe(GamificationErrors.CampaignNotEditable);

            ValuesOf(campaign).ShouldBe(before);
        }
    }

    [Fact]
    public void Ended_IsNeverEditable()
    {
        var campaign = In(CampaignStatus.Ended);

        campaign.HasOpenRules.ShouldBeFalse();
        campaign.Update(ValuesOf(campaign), Now).Error.ShouldBe(GamificationErrors.CampaignNotEditable);
    }

    [Fact]
    public void ErrorCodes_MatchTheApiSpecification()
    {
        GamificationErrors.CampaignNotEditable.Title.ShouldBe("لا يمكن تعديل هذه البيانات في حالة الحملة الحالية");
        GamificationErrors.CampaignStatusTransitionInvalid.Title.ShouldBe("لا يمكن تغيير حالة الحملة بهذا الشكل");
        GamificationErrors.CampaignWindowEnded.Title.ShouldBe("تاريخ نهاية الحملة فات، عدّل التاريخ الأول");
        GamificationErrors.NotFound.Code.ShouldBe("common.not_found");
        GamificationErrors.PreconditionFailed.Code.ShouldBe("common.precondition_failed");
    }
}
