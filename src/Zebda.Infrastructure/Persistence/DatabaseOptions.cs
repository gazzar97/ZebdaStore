using System.ComponentModel.DataAnnotations;

namespace Zebda.Infrastructure.Persistence;

/// <summary>Database settings. <see cref="ConnectionString"/> is bound from <c>ConnectionStrings:Zebda</c>.</summary>
public sealed class DatabaseOptions
{
    public const string SectionName = "Database";

    public const string ConnectionStringName = "Zebda";

    [Required(ErrorMessage = "ConnectionStrings:Zebda is required.")]
    public string ConnectionString { get; set; } = string.Empty;

    /// <summary>Apply EF Core migrations at startup (Development / Docker Compose only; production uses a migration bundle).</summary>
    public bool MigrateOnStartup { get; set; }
}
