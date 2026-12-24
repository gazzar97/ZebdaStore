using Zebda.Domain.Common;
using Zebda.Domain.Gamification.Evaluation;

namespace Zebda.Domain.Gamification.Groups;

/// <summary>What is known about a person at the moment of joining. DeviceHash and Ip: <c>null</c> = unknown, never empty.</summary>
public sealed record JoinFacts(JoinChannel Via, bool IsNewCustomer, string? DeviceHash, string? Ip);

/// <summary>One person of a group (<c>gamification.group_order_members</c>), the organiser included. Only <see cref="GroupOrder"/> changes it.</summary>
public sealed class GroupOrderMember : Entity
{
    private GroupOrderMember()
    {
    }

    internal GroupOrderMember(Guid groupOrderId, Guid customerId, GroupMemberRole role)
    {
        GroupOrderId = groupOrderId;
        CustomerId = customerId;
        Role = role;
    }

    public Guid GroupOrderId { get; private set; }

    public Guid CustomerId { get; private set; }

    public GroupMemberRole Role { get; private set; }

    public JoinChannel JoinedVia { get; private set; }

    public GroupMemberStatus Status { get; private set; }

    /// <summary>For statistics; the checkout decides again.</summary>
    public bool IsNewCustomerAtJoin { get; private set; }

    /// <summary>Set at checkout.</summary>
    public QualificationStatus? QualificationStatus { get; private set; }

    /// <summary>Set exactly with <see cref="Groups.QualificationStatus.NotQualified"/>.</summary>
    public DisqualificationReason? DisqualificationReason { get; private set; }

    /// <summary>Personal data for the fraud checks: never shown to customers, never logged.</summary>
    [AuditIgnore]
    public string? JoinDeviceHash { get; private set; }

    /// <summary>Personal data, as <see cref="JoinDeviceHash"/>.</summary>
    [AuditIgnore]
    public string? JoinIp { get; private set; }

    public DateTimeOffset JoinedAt { get; private set; }

    public DateTimeOffset? LeftAt { get; private set; }

    /// <summary>First join and rejoin alike, so a person who comes back is the last to join (D-069, D-072).</summary>
    internal void Join(JoinFacts facts, DateTimeOffset now)
    {
        Status = GroupMemberStatus.Active;
        JoinedVia = facts.Via;
        IsNewCustomerAtJoin = facts.IsNewCustomer;
        JoinDeviceHash = facts.DeviceHash;
        JoinIp = facts.Ip;
        JoinedAt = now;
        LeftAt = null;
    }

    internal void End(GroupMemberStatus status, DateTimeOffset now)
    {
        Status = status;
        LeftAt = now;
    }
}
