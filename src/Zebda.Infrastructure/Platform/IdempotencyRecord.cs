using Zebda.Domain.Common;

namespace Zebda.Infrastructure.Platform;

/// <summary>Row of <c>platform.idempotency_keys</c>. <see cref="ResponseStatus"/> is <c>null</c> while the first request runs.</summary>
public sealed class IdempotencyRecord
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromHours(24);

    public string Scope { get; set; } = string.Empty;

    public string Key { get; set; } = string.Empty;

    /// <summary>Hash of the request body; never audited (secret-naming rule of docs/05 §3.1).</summary>
    [AuditIgnore]
    public string RequestHash { get; set; } = string.Empty;

    public int? ResponseStatus { get; set; }

    public string? ResponseBody { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }
}
