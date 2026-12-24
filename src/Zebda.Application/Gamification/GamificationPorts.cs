using Zebda.Application.Common;
using Zebda.Application.Gamification.Admin;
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
