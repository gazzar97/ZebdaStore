using Zebda.Domain.Common;

namespace Zebda.Domain.Gamification.Campaigns;

/// <summary>
/// A gamified campaign (<c>gamification.campaigns</c>, auditable, 05 §3.6). It takes clean values that the caller has
/// checked (<see cref="CampaignFields"/>, <see cref="ICampaignType"/>); it owns the lifecycle and what may still change.
/// </summary>
public sealed class Campaign : Entity, IAuditable
{
    private Campaign()
    {
    }

    public CampaignType Type { get; private set; }

    /// <summary>For admins only.</summary>
    public string Name { get; private set; } = string.Empty;

    /// <summary>For customers.</summary>
    public string Title { get; private set; } = string.Empty;

    public string Description { get; private set; } = string.Empty;

    public Guid? BannerImageId { get; private set; }

    public CampaignStatus Status { get; private set; }

    public DateTimeOffset StartsAt { get; private set; }

    public DateTimeOffset EndsAt { get; private set; }

    public int Priority { get; private set; }

    public CampaignRules Rules { get; private set; } = null!;

    public int RulesVersion { get; private set; }

    public long? BudgetLimit { get; private set; }

    /// <summary>Running total in piastres; only conditional updates of checkout and reward jobs change it, never EF.</summary>
    [AuditIgnore]
    public long RewardCostCommitted { get; private set; }

    /// <summary>The budget paused the campaign, not an admin.</summary>
    public bool PausedByBudget { get; private set; }

    public Guid CreatedByAdminId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Whether every field, rules included, may still change (<c>Draft</c> and <c>Scheduled</c>).</summary>
    public bool HasOpenRules => Status is CampaignStatus.Draft or CampaignStatus.Scheduled;

    public static Campaign Create(CampaignType type, CampaignValues values, Guid createdByAdminId, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(values);

        var campaign = new Campaign { Type = type, Status = CampaignStatus.Draft, CreatedByAdminId = createdByAdminId, CreatedAt = now };
        campaign.ApplyLocked(values);
        campaign.ApplyOpen(values, now);
        return campaign;
    }

    /// <summary>
    /// <c>campaign.not_editable</c> in <c>Ended</c>, and in <c>Active</c>/<c>Paused</c> when a locked field (name, start,
    /// priority, rules) differs from the stored value (08 §3.3).
    /// </summary>
    public Result CheckEditable(CampaignValues values)
    {
        ArgumentNullException.ThrowIfNull(values);

        var editable = HasOpenRules
            || (Status != CampaignStatus.Ended
                && values.Name == Name
                && values.StartsAt == StartsAt
                && values.Priority == Priority
                && Rules.Equals(values.Rules));
        return editable ? Result.Success() : GamificationErrors.CampaignNotEditable;
    }

    /// <summary>Changes what the status allows; never the status itself, also when the start moves.</summary>
    public Result Update(CampaignValues values, DateTimeOffset now)
    {
        var editable = CheckEditable(values);
        if (editable.IsFailure)
        {
            return editable;
        }

        if (HasOpenRules)
        {
            ApplyLocked(values);
        }

        ApplyOpen(values, now);
        return Result.Success();
    }

    /// <summary>To <c>Scheduled</c> before the start, otherwise to <c>Active</c>.</summary>
    /// <returns><c>true</c> when the status changed.</returns>
    public Result<bool> Activate(DateTimeOffset now) => Status switch
    {
        CampaignStatus.Draft or CampaignStatus.Scheduled => Open(StartsAt > now ? CampaignStatus.Scheduled : CampaignStatus.Active, now),
        CampaignStatus.Active => false,
        _ => GamificationErrors.CampaignStatusTransitionInvalid,
    };

    /// <summary>Pausing a campaign the budget has already paused changes nothing, also not <see cref="PausedByBudget"/>.</summary>
    /// <returns><c>true</c> when the status changed.</returns>
    public Result<bool> Pause(DateTimeOffset now) => Status switch
    {
        CampaignStatus.Active => MoveTo(CampaignStatus.Paused, now),
        CampaignStatus.Paused => false,
        _ => GamificationErrors.CampaignStatusTransitionInvalid,
    };

    /// <summary>Works while the budget limit is still reached; the next checkout pauses again.</summary>
    /// <returns><c>true</c> when the status changed.</returns>
    public Result<bool> Resume(DateTimeOffset now) => Status switch
    {
        CampaignStatus.Paused => Open(CampaignStatus.Active, now),
        CampaignStatus.Active => false,
        _ => GamificationErrors.CampaignStatusTransitionInvalid,
    };

    /// <summary>Final, from every status.</summary>
    /// <returns><c>true</c> when the status changed.</returns>
    public Result<bool> End(DateTimeOffset now) => MoveTo(CampaignStatus.Ended, now);

    /// <summary>Takes new groups: <c>Active</c> and <c>startsAt ≤ now &lt; endsAt</c>.</summary>
    public bool IsLive(DateTimeOffset now) => IsLive(Status, StartsAt, EndsAt, now);

    public static bool IsLive(CampaignStatus status, DateTimeOffset startsAt, DateTimeOffset endsAt, DateTimeOffset now) =>
        status == CampaignStatus.Active && startsAt <= now && now < endsAt;

    /// <summary>To a status that takes, or will take, groups: not after the end.</summary>
    private Result<bool> Open(CampaignStatus next, DateTimeOffset now) =>
        EndsAt <= now ? GamificationErrors.CampaignWindowEnded : MoveTo(next, now);

    private bool MoveTo(CampaignStatus next, DateTimeOffset now)
    {
        if (next == Status)
        {
            return false;
        }

        Status = next;
        PausedByBudget = false;
        UpdatedAt = now;
        return true;
    }

    private void ApplyLocked(CampaignValues values)
    {
        Name = values.Name;
        StartsAt = values.StartsAt;
        Priority = values.Priority;
        Rules = values.Rules ?? throw new ArgumentException("A campaign needs rules.", nameof(values));
        RulesVersion = Rules.Version;
    }

    private void ApplyOpen(CampaignValues values, DateTimeOffset now)
    {
        Title = values.Title;
        Description = values.Description;
        BannerImageId = values.BannerImageId;
        EndsAt = values.EndsAt;
        BudgetLimit = values.BudgetLimit;
        UpdatedAt = now;
    }
}
