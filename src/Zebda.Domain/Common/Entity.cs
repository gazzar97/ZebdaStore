namespace Zebda.Domain.Common;

/// <summary>Base class for entities. Identifiers are time-ordered UUID v7 values generated in the application.</summary>
public abstract class Entity
{
    protected Entity()
        : this(Guid.CreateVersion7())
    {
    }

    protected Entity(Guid id)
    {
        Id = id;
    }

    public Guid Id { get; protected init; }
}
