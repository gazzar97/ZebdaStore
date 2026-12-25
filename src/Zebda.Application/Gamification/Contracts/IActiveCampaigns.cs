namespace Zebda.Application.Gamification.Contracts;

/// <param name="Text">The reward in a few words, e.g. <c>خصم 5%</c>.</param>
public sealed record ActiveCampaignTier(int QualifyingMembers, string Text);

/// <summary>A live campaign as everybody may see it (06 §2.6). The texts come from its rules.</summary>
/// <param name="Description">Can be empty.</param>
/// <param name="InviteeRewardText"><c>null</c> when friends get no reward.</param>
/// <param name="MaxMembers">Without the organiser.</param>
public sealed record ActiveCampaign(
    Guid Id,
    string Title,
    string Description,
    string? BannerUrl,
    string ParticipationRuleText,
    IReadOnlyList<ActiveCampaignTier> Tiers,
    string? InviteeRewardText,
    int JoinWindowMinutes,
    int MaxMembers,
    DateTime EndsAt);

/// <summary>The campaigns in which a group can be started now.</summary>
public interface IActiveCampaigns
{
    /// <summary>Live now, by priority (lower first), then id.</summary>
    /// <param name="limit"><c>null</c> = all.</param>
    Task<IReadOnlyList<ActiveCampaign>> GetAsync(int? limit, CancellationToken cancellationToken);
}
