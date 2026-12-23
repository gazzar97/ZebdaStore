namespace Zebda.Application.Abstractions;

/// <summary>
/// Explicit audit rows for admin actions on entities that are not <see cref="Domain.Common.IAuditable"/>. The other changes are
/// audited automatically.
/// </summary>
public interface IAuditTrail
{
    /// <summary>
    /// Adds the audit row <c>{entityType}.{verb}</c>, saved with the current unit of work. <paramref name="before"/> and
    /// <paramref name="after"/> are stored as camelCase JSON. Throws <see cref="InvalidOperationException"/> when the current
    /// actor is not an admin.
    /// </summary>
    void Record(string entityType, string verb, Guid entityId, object? before, object? after);
}
