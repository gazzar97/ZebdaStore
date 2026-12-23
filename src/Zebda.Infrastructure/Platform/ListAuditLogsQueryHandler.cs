using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Zebda.Application.Abstractions;
using Zebda.Application.Common.Paging;
using Zebda.Application.Identity.Contracts;
using Zebda.Application.Platform.AuditLogs;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Platform;

/// <summary><c>GET /admin/audit-logs</c>: filters, newest first, admin names through the Identity contract.</summary>
internal sealed class ListAuditLogsQueryHandler(ZebdaDbContext dbContext, IAdminUserDirectory directory)
    : IQueryHandler<ListAuditLogsQuery, PagedResponse<AuditLogEntryResponse>>
{
    public async Task<PagedResponse<AuditLogEntryResponse>> HandleAsync(ListAuditLogsQuery query, CancellationToken cancellationToken)
    {
        var logs = dbContext.AuditLogs.AsNoTracking();
        if (query.AdminUserId is { } adminUserId)
        {
            logs = logs.Where(l => l.AdminUserId == adminUserId);
        }

        if (!string.IsNullOrWhiteSpace(query.EntityType))
        {
            logs = logs.Where(l => l.EntityType == query.EntityType);
        }

        if (!string.IsNullOrWhiteSpace(query.Action))
        {
            logs = logs.Where(l => l.Action == query.Action);
        }

        if (query.From is { } from)
        {
            var fromUtc = from.ToUniversalTime();
            logs = logs.Where(l => l.CreatedAt >= fromUtc);
        }

        if (query.To is { } to)
        {
            var toUtc = to.ToUniversalTime();
            logs = logs.Where(l => l.CreatedAt < toUtc);
        }

        var total = await logs.CountAsync(cancellationToken);
        var page = Paging.OffsetOf(query.Page, query.PageSize, total) is not { } offset
            ? []
            : await logs
                .OrderByDescending(l => l.CreatedAt)
                .ThenByDescending(l => l.Id)
                .Skip(offset)
                .Take(query.PageSize)
                .ToListAsync(cancellationToken);

        var admins = await directory.GetByIdsAsync(page.Select(l => l.AdminUserId).Distinct().ToList(), cancellationToken);
        var items = page.Select(l =>
        {
            admins.TryGetValue(l.AdminUserId, out var admin);
            return new AuditLogEntryResponse(
                l.Id,
                l.AdminUserId,
                admin?.Email,
                admin?.FullName,
                l.Action,
                l.EntityType,
                l.EntityId,
                ParseJson(l.Before),
                ParseJson(l.After),
                l.Ip,
                l.CreatedAt.UtcDateTime);
        }).ToList();

        return new PagedResponse<AuditLogEntryResponse>(items, query.Page, query.PageSize, total);
    }

    private static JsonElement? ParseJson(string? json)
    {
        if (string.IsNullOrEmpty(json))
        {
            return null;
        }

        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }
}
