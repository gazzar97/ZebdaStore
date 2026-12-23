using System.Text.Json;
using System.Text.Json.Serialization;

namespace Zebda.Domain.Gamification.Campaigns;

/// <summary>
/// The rules of a group-order campaign (08 §3), as sent and as stored in <c>campaigns.rules</c>. Percentages are basis
/// points, amounts are piastres. JSON is read strictly: an unknown or missing member is refused, so a new member needs a
/// new <see cref="Version"/>. JSON can still hold <c>null</c> for a section or a list; <see cref="ICampaignType.Validate"/> reports it.
/// </summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CampaignRules
{
    public const int CurrentVersion = 1;

    public required int Version { get; init; }

    public required ParticipationRules Participation { get; init; }

    public required EligibilityRules Eligibility { get; init; }

    public required GroupRules Group { get; init; }

    public required OrganiserReward OrganiserReward { get; init; }

    /// <summary>Absent or <c>null</c> = no reward for the friends.</summary>
    public InviteeReward? InviteeReward { get; init; }

    /// <summary>Whether the reward may combine with promotions and promo codes (08 §7).</summary>
    public required bool Stackable { get; init; }
}

/// <summary>What a member must add to count (08 §4.2). Equal by value, lists included.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ParticipationRules
{
    public required ParticipationRule Rule { get; init; }

    public required long MinMemberSubtotal { get; init; }

    public required IReadOnlyList<Guid> EligibleProductIds { get; init; }

    public required IReadOnlyList<Guid> EligibleCategoryIds { get; init; }

    public required int MinEligibleQuantity { get; init; }

    public bool Equals(ParticipationRules? other) =>
        other is not null
        && Rule == other.Rule
        && MinMemberSubtotal == other.MinMemberSubtotal
        && MinEligibleQuantity == other.MinEligibleQuantity
        && ListEquality.Same(EligibleProductIds, other.EligibleProductIds)
        && ListEquality.Same(EligibleCategoryIds, other.EligibleCategoryIds);

    public override int GetHashCode() =>
        HashCode.Combine(Rule, MinMemberSubtotal, MinEligibleQuantity, ListEquality.Hash(EligibleProductIds), ListEquality.Hash(EligibleCategoryIds));
}

/// <summary>Who counts, and how often an organiser is rewarded (08 §4.1, §4.4).</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record EligibilityRules
{
    public required InviteeEligibility Invitees { get; init; }

    public required int MaxRewardedGroupsPerOrganiser { get; init; }

    public required int PeriodDays { get; init; }

    public required int MaxTimesSamePairRewarded { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record GroupRules
{
    public required int JoinWindowMinutes { get; init; }

    /// <summary>Members without the organiser.</summary>
    public required int MaxMembers { get; init; }

    /// <summary>Must be present; <c>null</c> = no cap.</summary>
    public required long? MaxMemberSubtotal { get; init; }

    public required int MinQualifyingMembersToCheckout { get; init; }
}

/// <summary>The organiser's reward; the highest tier reached applies. Equal by value, tiers included.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record OrganiserReward : IJsonOnDeserialized
{
    public required OrganiserRewardKind Kind { get; init; }

    public required RewardValueType ValueType { get; init; }

    public required RewardBasis Basis { get; init; }

    public required IReadOnlyList<RewardTier> Tiers { get; init; }

    public required long MaxAmount { get; init; }

    public required int CreditExpiryDays { get; init; }

    public bool Equals(OrganiserReward? other) =>
        other is not null
        && Kind == other.Kind
        && ValueType == other.ValueType
        && Basis == other.Basis
        && MaxAmount == other.MaxAmount
        && CreditExpiryDays == other.CreditExpiryDays
        && ListEquality.Same(Tiers, other.Tiers);

    public override int GetHashCode() => HashCode.Combine(Kind, ValueType, Basis, MaxAmount, CreditExpiryDays, ListEquality.Hash(Tiers));

    /// <summary>The serializer lets <c>null</c> into a list of records; like any other list element it is a shape error.</summary>
    void IJsonOnDeserialized.OnDeserialized()
    {
        if (Tiers is not null && Tiers.Any(t => t is null))
        {
            throw new JsonException("A tier must not be null.");
        }
    }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record RewardTier
{
    public required int QualifyingMembers { get; init; }

    /// <summary>Basis points or piastres, by <see cref="OrganiserReward.ValueType"/>.</summary>
    public required long Value { get; init; }
}

/// <summary>Credit for each counted friend after delivery.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record InviteeReward
{
    public required bool Enabled { get; init; }

    public required RewardValueType ValueType { get; init; }

    public required long Value { get; init; }

    public required int CreditExpiryDays { get; init; }
}

[JsonConverter(typeof(JsonStringEnumConverter<ParticipationRule>))]
public enum ParticipationRule
{
    CopyOrganiserCart,
    MinMemberSubtotal,
    EligibleProducts,
}

[JsonConverter(typeof(JsonStringEnumConverter<InviteeEligibility>))]
public enum InviteeEligibility
{
    NewCustomersOnly,
    AnyCustomer,
}

[JsonConverter(typeof(JsonStringEnumConverter<OrganiserRewardKind>))]
public enum OrganiserRewardKind
{
    /// <summary>A discount on this group order.</summary>
    Instant,

    /// <summary>Credit after delivery.</summary>
    Credit,
}

[JsonConverter(typeof(JsonStringEnumConverter<RewardValueType>))]
public enum RewardValueType
{
    Percent,
    Fixed,
}

[JsonConverter(typeof(JsonStringEnumConverter<RewardBasis>))]
public enum RewardBasis
{
    GroupSubtotal,
    OrganiserItemsSubtotal,
}

/// <summary>Records compare lists by reference; the rules compare them by content and order.</summary>
internal static class ListEquality
{
    public static bool Same<T>(IReadOnlyList<T>? left, IReadOnlyList<T>? right) =>
        ReferenceEquals(left, right) || (left is not null && right is not null && left.SequenceEqual(right));

    public static int Hash<T>(IReadOnlyList<T>? items)
    {
        var hash = default(HashCode);
        foreach (var item in items ?? [])
        {
            hash.Add(item);
        }

        return hash.ToHashCode();
    }
}
