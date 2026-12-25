using Zebda.Application.Common;
using Zebda.Application.Common.Paging;
using Zebda.Application.Gamification.Admin;
using Zebda.Application.Gamification.Groups;
using Zebda.Domain.Gamification.Campaigns;
using Zebda.Domain.Gamification.Groups;

namespace Zebda.Application.Gamification;

public interface ICampaignRepository
{
    void Add(Campaign campaign);

    Task<Campaign?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    /// <summary><b>Caller's transaction</b>: locks the row (<c>FOR UPDATE</c>) before reading it, so status changes queue up.</summary>
    Task<Campaign?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Sets the row version (<c>xmin</c>) the update must match (<c>If-Match</c>).</summary>
    void SetExpectedVersion(Campaign campaign, uint version);
}

/// <summary>Another group a person is active in; <see cref="Role"/> tells whether they organise it.</summary>
public sealed record OpenMembership(Guid GroupOrderId, GroupMemberRole Role);

/// <summary>"Open" always means <c>status = 'Open' AND expires_at &gt; now</c>, because the job closes a group some time after its end.</summary>
public interface IGroupOrderRepository
{
    void Add(GroupOrder group);

    /// <summary><b>Caller's transaction</b>: locks the group row (<c>FOR UPDATE</c>), then reads the group with everybody and all items.</summary>
    Task<GroupOrder?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>The id only, without tracking: the group itself must be read after its lock.</summary>
    Task<Guid?> FindIdByInviteCodeAsync(string inviteCode, CancellationToken cancellationToken);

    /// <summary>The open groups of the campaign in which the customer is active, own groups included.</summary>
    Task<IReadOnlyList<OpenMembership>> GetOpenMembershipsAsync(Guid campaignId, Guid customerId, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>The customer's own group of the campaign that is over but still stored as <c>Open</c>; there is at most one.</summary>
    Task<Guid?> FindOverdueOwnGroupAsync(Guid campaignId, Guid organiserId, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>Whether the customer organises an open group of any campaign.</summary>
    Task<bool> OrganisesOpenGroupAsync(Guid customerId, DateTimeOffset now, CancellationToken cancellationToken);
}

/// <summary>The facts of a group for its evaluation and price, in a fixed number of queries. No tracking and no lock: checkout calls it inside its own locks.</summary>
public interface IGroupDataReader
{
    /// <param name="now">The end of the period in which rewarded groups count.</param>
    /// <returns><c>null</c> = no such group. The status is not checked.</returns>
    Task<GroupData?> LoadAsync(Guid groupOrderId, DateTimeOffset now, CancellationToken cancellationToken);
}

/// <param name="Status">As stored: use <see cref="GroupOrder.StatusAt(GroupOrderStatus, DateTimeOffset, DateTimeOffset)"/>.</param>
/// <param name="CampaignTitle">As it is now, not when the group was created.</param>
public sealed record GroupHead(GroupOrderStatus Status, DateTimeOffset ExpiresAt, string InviteCode, string CampaignTitle, Guid? OrderId);

/// <param name="Status">As stored, like <see cref="GroupHead.Status"/>.</param>
/// <param name="MemberCount">Active members without the organiser.</param>
public sealed record MyGroup(
    Guid Id,
    string CampaignTitle,
    Guid OrganiserId,
    GroupMemberRole ViewerRole,
    GroupOrderStatus Status,
    int MemberCount,
    DateTimeOffset ExpiresAt,
    DateTimeOffset CreatedAt);

/// <param name="Status">As stored, like <see cref="GroupHead.Status"/>.</param>
/// <param name="CampaignTitle">As it is now.</param>
/// <param name="Rules">The group's snapshot of the campaign rules.</param>
/// <param name="MemberCount">Active members without the organiser.</param>
public sealed record GroupInvite(GroupOrderStatus Status, DateTimeOffset ExpiresAt, Guid OrganiserId, string CampaignTitle, CampaignRules Rules, int MemberCount);

/// <summary>What the customer endpoints show about a group besides its facts and price. No tracking.</summary>
public interface IGroupViewReader
{
    /// <returns><c>null</c> = no such group. The caller checks who may see it.</returns>
    Task<GroupHead?> GetHeadAsync(Guid groupOrderId, CancellationToken cancellationToken);

    /// <param name="inviteCode">In the stored form (<see cref="InviteCode.Normalize"/>).</param>
    /// <returns><c>null</c> = no such group.</returns>
    Task<GroupInvite?> GetInviteAsync(string inviteCode, CancellationToken cancellationToken);

    /// <summary>The groups in which the customer is active, as organiser or member, newest first.</summary>
    /// <param name="status">By <paramref name="now"/>: <c>Open</c> leaves overdue groups out and <c>Expired</c> includes them.</param>
    Task<PagedResponse<MyGroup>> ListMineAsync(
        Guid customerId, GroupOrderStatus? status, DateTimeOffset now, int page, int pageSize, CancellationToken cancellationToken);
}

/// <summary>Appends to <c>gamification_events</c>; saved with the caller's unit of work.</summary>
public interface IGamificationEventLog
{
    void Add(GamificationEvent gamificationEvent);
}

public interface IInviteCodeGenerator
{
    /// <summary>A random code in the stored form (<see cref="InviteCode"/>); the caller checks that it is free.</summary>
    string Generate();
}

/// <summary>The admin read model of one campaign with its <c>ETag</c> version (no tracking).</summary>
public interface ICampaignAdminReader
{
    Task<Versioned<AdminCampaignResponse>?> GetAsync(Guid id, CancellationToken cancellationToken);
}
