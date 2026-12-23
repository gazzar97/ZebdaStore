using Zebda.Application.Common;
using Zebda.Application.Gamification.Admin;
using Zebda.Domain.Gamification.Campaigns;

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

/// <summary>The admin read model of one campaign with its <c>ETag</c> version (no tracking).</summary>
public interface ICampaignAdminReader
{
    Task<Versioned<AdminCampaignResponse>?> GetAsync(Guid id, CancellationToken cancellationToken);
}
