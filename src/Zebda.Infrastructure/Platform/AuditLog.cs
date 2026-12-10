namespace Zebda.Infrastructure.Platform;

/// <summary>Row of <c>platform.audit_logs</c> (append-only).</summary>
public sealed class AuditLog
{
    public Guid Id { get; set; }

    public Guid AdminUserId { get; set; }

    /// <summary>e.g. <c>product.update</c>.</summary>
    public string Action { get; set; } = string.Empty;

    public string EntityType { get; set; } = string.Empty;

    public string EntityId { get; set; } = string.Empty;

    /// <summary>JSON of scalar properties before the change (<c>jsonb</c>).</summary>
    public string? Before { get; set; }

    /// <summary>JSON of scalar properties after the change (<c>jsonb</c>).</summary>
    public string? After { get; set; }

    public string? Ip { get; set; }

    public string? UserAgent { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
