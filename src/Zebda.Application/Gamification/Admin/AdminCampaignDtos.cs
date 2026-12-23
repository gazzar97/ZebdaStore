using Zebda.Application.Common.Paging;
using Zebda.Domain.Gamification.Campaigns;

namespace Zebda.Application.Gamification.Admin;

/// <summary><c>POST</c>/<c>PUT /admin/campaigns</c> and <c>POST /admin/campaigns/validate</c>. The names may be <c>null</c> in JSON.</summary>
public sealed record CampaignRequest(
    string Name,
    string Title,
    string? Description,
    Guid? BannerImageId,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    int Priority,
    long? BudgetLimit,
    CampaignRules? Rules)
{
    /// <summary>The cleaned-up values: what is checked, compared and stored.</summary>
    public CampaignValues ToValues() =>
        CampaignFields.Clean(new(Name, Title, Description ?? string.Empty, BannerImageId, StartsAt, EndsAt, Priority, BudgetLimit, Rules));
}

/// <summary>A campaign for the admin (<c>GET {id}</c>, <c>POST</c> 201, <c>PUT</c> 200).</summary>
public sealed record AdminCampaignResponse(
    Guid Id,
    CampaignType Type,
    string Name,
    string Title,
    string Description,
    Guid? BannerImageId,
    string? BannerUrl,
    DateTime StartsAt,
    DateTime EndsAt,
    int Priority,
    long? BudgetLimit,
    long RewardCostCommitted,
    CampaignStatus Status,
    bool IsLive,
    bool PausedByBudget,
    CampaignRules Rules,
    string RulesSummary,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public sealed record AdminCampaignListItem(
    Guid Id,
    string Name,
    string Title,
    CampaignStatus Status,
    bool IsLive,
    bool PausedByBudget,
    DateTime StartsAt,
    DateTime EndsAt,
    int Priority,
    long? BudgetLimit,
    long RewardCostCommitted,
    DateTime UpdatedAt);

/// <summary><c>summary</c> is <c>null</c> when the rules have errors.</summary>
public sealed record CampaignValidationResponse(IReadOnlyDictionary<string, string[]> Errors, IReadOnlyList<string> Warnings, string? Summary);

/// <summary><c>GET /admin/campaigns</c>: <c>q</c> = name contains (case-insensitive); <c>status</c> = <c>CampaignStatus</c> name.</summary>
public sealed record AdminListCampaignsQuery(string? Q = null, string? Status = null, int Page = 1, int PageSize = Paging.DefaultPageSize)
{
    public CampaignStatus? StatusFilter => CampaignStatusFilter.TryParse(Status, out var status) ? status : null;
}

public sealed record AdminGetCampaignQuery(Guid Id);

public sealed record ValidateCampaignQuery(CampaignRequest Request);

public sealed record UpdateCampaignCommand(Guid Id, uint ExpectedVersion, CampaignRequest Request);

/// <summary>Lifecycle actions (06 §3.5).</summary>
public enum CampaignAction
{
    Activate,
    Pause,
    Resume,
    End,
}

public sealed record SetCampaignStatusCommand(Guid Id, CampaignAction Action);

/// <summary>The admin <c>status</c> filter: case-insensitive <c>CampaignStatus</c> names only (no numbers).</summary>
public static class CampaignStatusFilter
{
    public static bool TryParse(string? value, out CampaignStatus? status)
    {
        status = null;
        if (string.IsNullOrWhiteSpace(value))
        {
            return true;
        }

        foreach (var candidate in Enum.GetValues<CampaignStatus>())
        {
            if (string.Equals(candidate.ToString(), value.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                status = candidate;
                return true;
            }
        }

        return false;
    }
}
