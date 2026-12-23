using System.Text.Json;
using Zebda.Application.Abstractions;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Platform;

/// <summary><see cref="IAuditTrail"/>: adds the row to the request's <see cref="ZebdaDbContext"/>.</summary>
internal sealed class AuditTrail(ZebdaDbContext dbContext, ICurrentActor currentActor, TimeProvider timeProvider) : IAuditTrail
{
    public void Record(string entityType, string verb, Guid entityId, object? before, object? after)
    {
        if (currentActor is not { Kind: ActorKind.Admin, Id: { } adminUserId })
        {
            throw new InvalidOperationException("Only an admin's action can be audited.");
        }

        dbContext.AuditLogs.Add(new AuditLog
        {
            Id = Guid.CreateVersion7(),
            AdminUserId = adminUserId,
            Action = $"{entityType}.{verb}",
            EntityType = entityType,
            EntityId = entityId.ToString(),
            Before = Serialize(before),
            After = Serialize(after),
            Ip = currentActor.Ip,
            UserAgent = currentActor.UserAgent,
            CreatedAt = timeProvider.GetUtcNow(),
        });
    }

    private static string? Serialize(object? value) => value is null ? null : JsonSerializer.Serialize(value, JsonSerializerOptions.Web);
}
