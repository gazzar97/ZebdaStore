using Zebda.Domain.Common;

namespace Zebda.Domain.Gamification.Groups;

/// <summary>Something that happened (<c>gamification.gamification_events</c>); append-only.</summary>
public sealed class GamificationEvent : Entity
{
    private GamificationEvent()
    {
    }

    public Guid? CampaignId { get; private set; }

    public Guid? GroupOrderId { get; private set; }

    /// <summary>The person the event is about, who is not always the one who did it.</summary>
    public Guid? CustomerId { get; private set; }

    public GamificationEventType Type { get; private set; }

    /// <summary>JSON with ids, numbers and enum names only; never names, phones, device hashes or IPs.</summary>
    public string Data { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public static GamificationEvent Create(GamificationEventType type, Guid? campaignId, Guid? groupOrderId, Guid? customerId, string data, DateTimeOffset now) =>
        new() { Type = type, CampaignId = campaignId, GroupOrderId = groupOrderId, CustomerId = customerId, Data = data, CreatedAt = now };
}
