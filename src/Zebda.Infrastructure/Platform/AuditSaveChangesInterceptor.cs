using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Zebda.Application.Abstractions;
using Zebda.Domain.Common;

namespace Zebda.Infrastructure.Platform;

/// <summary>
/// Writes one <see cref="AuditLog"/> per added/modified/deleted <see cref="IAuditable"/> entity, in the same
/// <c>SaveChanges</c>, when the current actor is an admin.
/// </summary>
public sealed class AuditSaveChangesInterceptor(ICurrentActor currentActor, TimeProvider timeProvider) : SaveChangesInterceptor
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        ArgumentNullException.ThrowIfNull(eventData);
        AddAuditLogs(eventData.Context);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(eventData);
        AddAuditLogs(eventData.Context);
        return ValueTask.FromResult(result);
    }

    private void AddAuditLogs(DbContext? context)
    {
        if (context is null || currentActor.Kind != ActorKind.Admin)
        {
            return;
        }

        var adminUserId = currentActor.Id
            ?? throw new InvalidOperationException("An admin actor must have an id to be audited.");

        context.ChangeTracker.DetectChanges();

        var entries = context.ChangeTracker.Entries()
            .Where(e => e.Entity is IAuditable && e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .ToList();

        var now = timeProvider.GetUtcNow();
        foreach (var entry in entries)
        {
            var entityType = ToSnakeCase(entry.Metadata.ClrType.Name);
            var (verb, before, after) = entry.State switch
            {
                EntityState.Added => ("create", null, Serialize(entry, original: false)),
                EntityState.Modified => ("update", Serialize(entry, original: true), Serialize(entry, original: false)),
                _ => ("delete", Serialize(entry, original: true), (string?)null),
            };

            context.Add(new AuditLog
            {
                Id = Guid.CreateVersion7(),
                AdminUserId = adminUserId,
                Action = $"{entityType}.{verb}",
                EntityType = entityType,
                EntityId = GetEntityId(entry),
                Before = before,
                After = after,
                Ip = currentActor.Ip,
                UserAgent = currentActor.UserAgent,
                CreatedAt = now,
            });
        }
    }

    private static string Serialize(EntityEntry entry, bool original)
    {
        var values = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var property in entry.Properties)
        {
            if (IsIgnored(property.Metadata))
            {
                continue;
            }

            var name = JsonNamingPolicy.CamelCase.ConvertName(property.Metadata.Name);
            values[name] = original ? property.OriginalValue : property.CurrentValue;
        }

        return JsonSerializer.Serialize(values, JsonOptions);
    }

    private static bool IsIgnored(Microsoft.EntityFrameworkCore.Metadata.IProperty property) =>
        property.PropertyInfo?.IsDefined(typeof(AuditIgnoreAttribute), inherit: true) == true;

    private static string GetEntityId(EntityEntry entry)
    {
        if (entry.Entity is Entity entity)
        {
            return entity.Id.ToString();
        }

        var key = entry.Metadata.FindPrimaryKey();
        return key is null
            ? string.Empty
            : string.Join(',', key.Properties.Select(p => Convert.ToString(entry.Property(p.Name).CurrentValue, System.Globalization.CultureInfo.InvariantCulture)));
    }

    internal static string ToSnakeCase(string name)
    {
        var builder = new StringBuilder(name.Length + 8);
        for (var i = 0; i < name.Length; i++)
        {
            var c = name[i];
            if (char.IsUpper(c))
            {
                if (i > 0)
                {
                    builder.Append('_');
                }

                builder.Append(char.ToLowerInvariant(c));
            }
            else
            {
                builder.Append(c);
            }
        }

        return builder.ToString();
    }
}
