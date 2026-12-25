using Zebda.Application.Abstractions;
using Zebda.Application.Common.Paging;
using Zebda.Application.Identity.Contracts;
using Zebda.Domain.Common;
using Zebda.Domain.Gamification;
using Zebda.Domain.Gamification.Campaigns;
using Zebda.Domain.Gamification.Groups;

namespace Zebda.Application.Gamification.Groups;

/// <summary><c>GET /group-orders/{id}</c>, and the answer of the commands that return the group, after they have committed.</summary>
internal sealed class GetGroupOrderHandler(GroupViewBuilder views) : IQueryHandler<GetGroupOrderQuery, Result<GroupOrderResponse>>
{
    public Task<Result<GroupOrderResponse>> HandleAsync(GetGroupOrderQuery query, CancellationToken cancellationToken) =>
        views.BuildAsync(query.GroupOrderId, query.CustomerId, cancellationToken);
}

/// <summary><c>GET /group-orders/invite/{code}</c>: for everybody, so no evaluation, and no name except the organiser's.</summary>
internal sealed class GetGroupInviteHandler(IGroupViewReader groups, ICustomerDirectory customers, TimeProvider timeProvider)
    : IQueryHandler<GetGroupInviteQuery, Result<GroupInvitePreview>>
{
    public async Task<Result<GroupInvitePreview>> HandleAsync(GetGroupInviteQuery query, CancellationToken cancellationToken)
    {
        if (InviteCode.Normalize(query.Code) is not { } code || await groups.GetInviteAsync(code, cancellationToken) is not { } group)
        {
            return GroupErrors.NotFound;
        }

        var now = UtcTime.ToStored(timeProvider.GetUtcNow());
        var status = GroupOrder.StatusAt(group.Status, group.ExpiresAt, now);
        var organiser = (await customers.GetSummariesAsync([group.OrganiserId], cancellationToken)).GetValueOrDefault(group.OrganiserId);
        var rules = group.Rules;
        return new GroupInvitePreview(
            status,
            GroupTexts.Name(GroupMemberRole.Organiser, organiser?.FirstName),
            group.CampaignTitle,
            CampaignSummary.Friend(rules.Participation, rules.Eligibility.Invitees),
            CampaignSummary.Organiser(rules.OrganiserReward, rules.Group.MaxMembers),
            CampaignSummary.InviteeOrNull(rules.InviteeReward),
            group.MemberCount,
            group.MemberCount >= rules.Group.MaxMembers,
            group.ExpiresAt.UtcDateTime,
            GroupViewBuilder.SecondsRemaining(status, group.ExpiresAt, now));
    }
}

/// <summary><c>GET /group-orders/mine</c>: newest first. It says nothing about rewards.</summary>
internal sealed class ListMyGroupOrdersHandler(IGroupViewReader groups, ICustomerDirectory customers, TimeProvider timeProvider)
    : IQueryHandler<ListMyGroupOrdersQuery, PagedResponse<GroupOrderSummary>>
{
    public async Task<PagedResponse<GroupOrderSummary>> HandleAsync(ListMyGroupOrdersQuery query, CancellationToken cancellationToken)
    {
        var now = UtcTime.ToStored(timeProvider.GetUtcNow());
        var page = await groups.ListMineAsync(query.CustomerId, query.StatusFilter, now, query.Page, query.PageSize, cancellationToken);
        var organisers = await customers.GetSummariesAsync([.. page.Items.Select(g => g.OrganiserId).Distinct()], cancellationToken);
        return new(
            [
                .. page.Items.Select(g =>
                {
                    var status = GroupOrder.StatusAt(g.Status, g.ExpiresAt, now);
                    return new GroupOrderSummary(
                        g.Id,
                        g.CampaignTitle,
                        GroupTexts.Name(GroupMemberRole.Organiser, organisers.GetValueOrDefault(g.OrganiserId)?.FirstName),
                        g.ViewerRole,
                        status,
                        g.MemberCount,
                        g.ExpiresAt.UtcDateTime,
                        GroupViewBuilder.SecondsRemaining(status, g.ExpiresAt, now),
                        g.CreatedAt.UtcDateTime);
                }),
            ],
            page.Page,
            page.PageSize,
            page.TotalCount);
    }
}
