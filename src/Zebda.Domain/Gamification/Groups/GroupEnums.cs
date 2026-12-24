namespace Zebda.Domain.Gamification.Groups;

/// <summary><c>Open → CheckedOut | Expired | Cancelled</c>. The stored value can still be <see cref="Open"/> after the end: use <see cref="GroupOrder.StatusAt"/>.</summary>
public enum GroupOrderStatus
{
    Open,
    CheckedOut,
    Expired,
    Cancelled,
}

public enum GroupMemberRole
{
    Organiser,
    Member,
}

/// <summary><see cref="Left"/> may join again, <see cref="Removed"/> may not (D-072).</summary>
public enum GroupMemberStatus
{
    Active,
    Left,
    Removed,
}

public enum JoinChannel
{
    App,
    Web,
}

public enum QualificationStatus
{
    Qualified,
    NotQualified,
}

public enum BeneficiaryRole
{
    Organiser,
    Invitee,
}

public enum RewardKind
{
    InstantPercent,
    InstantFixed,
    Credit,
}

/// <summary><see cref="Applied"/> = a discount on the order; <see cref="Pending"/> = credit that waits for the delivery.</summary>
public enum CampaignRewardStatus
{
    Applied,
    Pending,
    Granted,
    Reversed,
    Void,
}

/// <summary>The names are stored in <c>gamification_events.type</c> (05 §3.6), so they must not change.</summary>
public enum GamificationEventType
{
    GroupCreated,
    MemberJoined,
    MemberLeft,
    MemberRemoved,
    ItemsChanged,
    CheckedOut,
    ExpiringSoon,
    TierReached,
    Expired,
    Cancelled,
    RewardApplied,
    RewardGranted,
    RewardReversed,
    FraudSignal,
}
