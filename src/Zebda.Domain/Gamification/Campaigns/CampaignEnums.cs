using System.Text.Json.Serialization;

namespace Zebda.Domain.Gamification.Campaigns;

/// <summary>What a campaign rewards (<c>campaigns.type</c>); its rules are typed by it.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<CampaignType>))]
public enum CampaignType
{
    GroupOrder,
}

/// <summary><c>Draft → Scheduled → Active ⇄ Paused → Ended</c>; <c>Ended</c> is final.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<CampaignStatus>))]
public enum CampaignStatus
{
    Draft,
    Scheduled,
    Active,
    Paused,
    Ended,
}
