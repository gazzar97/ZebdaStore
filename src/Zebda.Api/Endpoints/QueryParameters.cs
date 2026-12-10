using Microsoft.AspNetCore.Mvc;
using Zebda.Application.Common.Paging;
using Zebda.Application.Identity.Admin;
using Zebda.Application.Platform.AuditLogs;

namespace Zebda.Api.Endpoints;

/// <summary>Query string of <c>GET /admin/admin-users</c> with the documented camelCase names.</summary>
public sealed class AdminUsersQueryParameters
{
    [FromQuery(Name = "q")]
    public string? Q { get; init; }

    [FromQuery(Name = "isActive")]
    public bool? IsActive { get; init; }

    [FromQuery(Name = "page")]
    public int? Page { get; init; }

    [FromQuery(Name = "pageSize")]
    public int? PageSize { get; init; }

    public ListAdminUsersQuery ToQuery() => new(Q, IsActive, Page ?? 1, PageSize ?? Paging.DefaultPageSize);
}

/// <summary>Query string of <c>GET /admin/audit-logs</c> with the documented camelCase names.</summary>
public sealed class AuditLogsQueryParameters
{
    [FromQuery(Name = "adminUserId")]
    public Guid? AdminUserId { get; init; }

    [FromQuery(Name = "entityType")]
    public string? EntityType { get; init; }

    [FromQuery(Name = "action")]
    public string? Action { get; init; }

    /// <summary>UTC instant, inclusive.</summary>
    [FromQuery(Name = "from")]
    public DateTimeOffset? From { get; init; }

    /// <summary>UTC instant, exclusive.</summary>
    [FromQuery(Name = "to")]
    public DateTimeOffset? To { get; init; }

    [FromQuery(Name = "page")]
    public int? Page { get; init; }

    [FromQuery(Name = "pageSize")]
    public int? PageSize { get; init; }

    public ListAuditLogsQuery ToQuery() => new(AdminUserId, EntityType, Action, From, To, Page ?? 1, PageSize ?? Paging.DefaultPageSize);
}
