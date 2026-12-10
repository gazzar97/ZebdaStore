using System.Collections.Concurrent;
using Zebda.Domain.Common;

namespace Zebda.Infrastructure.Platform;

/// <summary>Maps the <c>type</c> column of an outbox row back to the domain event CLR type.</summary>
public sealed class DomainEventTypeRegistry
{
    private readonly ConcurrentDictionary<string, Type> _cache = new(StringComparer.Ordinal);

    public static string GetName(Type eventType)
    {
        ArgumentNullException.ThrowIfNull(eventType);
        return eventType.FullName ?? eventType.Name;
    }

    public Type? Resolve(string typeName)
    {
        if (_cache.TryGetValue(typeName, out var cached))
        {
            return cached;
        }

        var resolved = AppDomain.CurrentDomain.GetAssemblies()
            .Where(a => a.GetName().Name?.StartsWith("Zebda", StringComparison.Ordinal) == true)
            .Select(a => a.GetType(typeName, throwOnError: false))
            .FirstOrDefault(t => t is not null && !t.IsAbstract && typeof(IDomainEvent).IsAssignableFrom(t));

        if (resolved is not null)
        {
            _cache[typeName] = resolved;
        }

        return resolved;
    }
}
