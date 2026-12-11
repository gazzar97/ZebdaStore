using System.Text.Json;
using FluentValidation;
using Zebda.Application.Common.Paging;

namespace Zebda.Application.Platform.AuditLogs;

/// <summary><c>GET /admin/audit-logs</c> filters; <c>from</c> inclusive, <c>to</c> exclusive (UTC instants).</summary>
public sealed record ListAuditLogsQuery(
    Guid? AdminUserId = null,
    string? EntityType = null,
    string? Action = null,
    DateTimeOffset? From = null,
    DateTimeOffset? To = null,
    int Page = 1,
    int PageSize = Paging.DefaultPageSize);

/// <summary>One audit row; <c>before</c>/<c>after</c> are the stored JSON objects.</summary>
public sealed record AuditLogEntryResponse(
    Guid Id,
    Guid AdminUserId,
    string? AdminEmail,
    string? AdminFullName,
    string Action,
    string EntityType,
    string EntityId,
    JsonElement? Before,
    JsonElement? After,
    string? Ip,
    DateTime CreatedAt);

public sealed class ListAuditLogsQueryValidator : AbstractValidator<ListAuditLogsQuery>
{
    public ListAuditLogsQueryValidator()
    {
        RuleFor(q => q.Page).GreaterThanOrEqualTo(1).WithMessage("رقم الصفحة غير صحيح");
        RuleFor(q => q.PageSize).InclusiveBetween(1, Paging.MaxPageSize).WithMessage($"حجم الصفحة يجب أن يكون بين 1 و{Paging.MaxPageSize}");
        RuleFor(q => q.EntityType).MaximumLength(100).WithMessage("نوع الكيان طويل جداً");
        RuleFor(q => q.Action).MaximumLength(150).WithMessage("العملية طويلة جداً");
        RuleFor(q => q.To)
            .GreaterThan(q => q.From!.Value).When(q => q.From is not null && q.To is not null)
            .WithMessage("تاريخ النهاية يجب أن يكون بعد تاريخ البداية");
    }
}
