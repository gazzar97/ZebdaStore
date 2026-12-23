using Zebda.Domain.Common;
using Zebda.Domain.Gamification;
using Zebda.Domain.Gamification.Campaigns;
using static Zebda.Domain.Tests.Gamification.CampaignTestData;

namespace Zebda.Domain.Tests.Gamification;

/// <summary>P5 B1 AC 6, 7 and 10: the 20 cells of the lifecycle table around <c>startsAt</c> and <c>endsAt</c>.</summary>
public class CampaignLifecycleTests
{
    private const string Invalid = "campaign.status_transition_invalid";
    private const string WindowEnded = "campaign.window_ended";
    private const string NoChange = "-";

    private static readonly DateTimeOffset Start = Now;
    private static readonly DateTimeOffset End = Now.AddDays(10);

    /// <summary>Status, action, then the outcome before the start, inside the window and after the end.</summary>
    public static TheoryData<CampaignStatus, string, string, string, string> Cells => new()
    {
        { CampaignStatus.Draft, "activate", "Scheduled", "Active", WindowEnded },
        { CampaignStatus.Draft, "pause", Invalid, Invalid, Invalid },
        { CampaignStatus.Draft, "resume", Invalid, Invalid, Invalid },
        { CampaignStatus.Draft, "end", "Ended", "Ended", "Ended" },
        { CampaignStatus.Scheduled, "activate", NoChange, "Active", WindowEnded },
        { CampaignStatus.Scheduled, "pause", Invalid, Invalid, Invalid },
        { CampaignStatus.Scheduled, "resume", Invalid, Invalid, Invalid },
        { CampaignStatus.Scheduled, "end", "Ended", "Ended", "Ended" },
        { CampaignStatus.Active, "activate", NoChange, NoChange, NoChange },
        { CampaignStatus.Active, "pause", "Paused", "Paused", "Paused" },
        { CampaignStatus.Active, "resume", NoChange, NoChange, NoChange },
        { CampaignStatus.Active, "end", "Ended", "Ended", "Ended" },
        { CampaignStatus.Paused, "activate", Invalid, Invalid, Invalid },
        { CampaignStatus.Paused, "pause", NoChange, NoChange, NoChange },
        { CampaignStatus.Paused, "resume", "Active", "Active", WindowEnded },
        { CampaignStatus.Paused, "end", "Ended", "Ended", "Ended" },
        { CampaignStatus.Ended, "activate", Invalid, Invalid, Invalid },
        { CampaignStatus.Ended, "pause", Invalid, Invalid, Invalid },
        { CampaignStatus.Ended, "resume", Invalid, Invalid, Invalid },
        { CampaignStatus.Ended, "end", NoChange, NoChange, NoChange },
    };

    [Fact]
    public void TheTableHas20Cells() => Cells.Count.ShouldBe(20);

    [Theory]
    [MemberData(nameof(Cells))]
    public void Cell_AroundBothDates(CampaignStatus from, string action, string beforeStart, string inside, string afterEnd)
    {
        foreach (var (now, expected) in new[]
        {
            (Start - Microsecond, beforeStart), (Start, inside), (Start + Microsecond, inside),
            (End - Microsecond, inside), (End, afterEnd), (End + Microsecond, afterEnd),
        })
        {
            var campaign = In(from, Values(Start, End));
            var updatedAt = campaign.UpdatedAt;

            var result = Act(campaign, action, now);

            var label = $"{from} {action} at {now:O}";
            if (expected is Invalid or WindowEnded)
            {
                result.Error.Code.ShouldBe(expected, label);
                result.Error.Type.ShouldBe(ErrorType.Conflict);
            }
            else
            {
                result.Value.ShouldBe(expected != NoChange, label);
            }

            var changed = result.IsSuccess && result.Value;
            campaign.Status.ShouldBe(changed ? Enum.Parse<CampaignStatus>(expected) : from, label);
            campaign.UpdatedAt.ShouldBe(changed ? now : updatedAt, label);
        }
    }

    [Theory]
    [InlineData("activate", CampaignStatus.Draft)]
    [InlineData("resume", CampaignStatus.Paused)]
    public void WindowEnded_IsLiftedByALaterEnd(string action, CampaignStatus from)
    {
        var campaign = In(from, Values(Start, End));
        Act(campaign, action, End).Error.ShouldBe(GamificationErrors.CampaignWindowEnded);

        campaign.Update(Values(Start, End.AddDays(1)), End).IsSuccess.ShouldBeTrue();

        Act(campaign, action, End).Value.ShouldBeTrue();
        campaign.Status.ShouldBe(CampaignStatus.Active);
    }

    [Theory]
    [InlineData("pause", true, false)]
    [InlineData("resume", false, true)]
    [InlineData("end", false, true)]
    public void BudgetPause_IsClearedByResumeAndEndOnly(string action, bool flag, bool changed)
    {
        var campaign = In(CampaignStatus.Paused, Values(Start, End));
        // B4 sets the flag; until then only the database has it.
        typeof(Campaign).GetProperty(nameof(Campaign.PausedByBudget))!.SetValue(campaign, true);

        Act(campaign, action, Start).Value.ShouldBe(changed);

        campaign.PausedByBudget.ShouldBe(flag);
    }

    [Fact]
    public void IsLive_NeedsActiveAndTheWindow()
    {
        var active = In(CampaignStatus.Active, Values(Start, End));
        active.IsLive(Start - Microsecond).ShouldBeFalse();
        active.IsLive(Start).ShouldBeTrue();
        active.IsLive(End - Microsecond).ShouldBeTrue();
        active.IsLive(End).ShouldBeFalse();
        foreach (var status in new[] { CampaignStatus.Draft, CampaignStatus.Scheduled, CampaignStatus.Paused, CampaignStatus.Ended })
        {
            In(status, Values(Start, End)).IsLive(Start).ShouldBeFalse(status.ToString());
        }
    }

    private static Result<bool> Act(Campaign campaign, string action, DateTimeOffset now) => action switch
    {
        "activate" => campaign.Activate(now),
        "pause" => campaign.Pause(now),
        "resume" => campaign.Resume(now),
        _ => campaign.End(now),
    };
}
