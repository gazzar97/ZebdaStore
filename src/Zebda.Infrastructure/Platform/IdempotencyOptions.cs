using System.ComponentModel.DataAnnotations;

namespace Zebda.Infrastructure.Platform;

/// <summary>Idempotency settings (section <c>Idempotency</c>, D-047).</summary>
public sealed class IdempotencyOptions
{
    public const string SectionName = "Idempotency";

    /// <summary>An in-progress key older than this is treated as abandoned and may be taken over by the same request.</summary>
    [Range(10, 3600)]
    public int InProgressTimeoutSeconds { get; set; } = 120;
}
