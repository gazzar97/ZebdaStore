using Zebda.Domain.Common;

namespace Zebda.Infrastructure.Platform.Settings;

/// <summary>Row of <c>platform.app_settings</c> (05 §3.9, auditable as <c>app_setting</c>); the key is the PK.</summary>
public sealed class AppSetting : IAuditable
{
    public string Key { get; set; } = string.Empty;

    /// <summary>camelCase JSON of the typed section (<c>jsonb</c>).</summary>
    public string Value { get; set; } = "{}";

    public Guid UpdatedByAdminId { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
