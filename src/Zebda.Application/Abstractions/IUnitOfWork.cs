namespace Zebda.Application.Abstractions;

/// <summary>The request's unit of work (one <c>DbContext</c>); outbox rows commit with the business change.</summary>
public interface IUnitOfWork
{
    /// <summary>Saves tracked changes. Throws <see cref="ConcurrencyConflictException"/> when a row version is stale.</summary>
    Task SaveChangesAsync(CancellationToken cancellationToken);

    /// <summary>Starts a database transaction; disposing it without <see cref="IUnitOfWorkTransaction.CommitAsync"/> rolls back.</summary>
    Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken cancellationToken);
}

public interface IUnitOfWorkTransaction : IAsyncDisposable
{
    Task CommitAsync(CancellationToken cancellationToken);
}

/// <summary>An optimistic-concurrency check (row version / <c>xmin</c>) failed while saving.</summary>
public sealed class ConcurrencyConflictException : Exception
{
    public ConcurrencyConflictException()
    {
    }

    public ConcurrencyConflictException(string message)
        : base(message)
    {
    }

    public ConcurrencyConflictException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>Which database constraint a save violated.</summary>
public enum ConstraintViolationKind
{
    /// <summary>SQLSTATE 23505.</summary>
    Unique,

    /// <summary>SQLSTATE 23503.</summary>
    ForeignKey,
}

/// <summary>
/// A unique or foreign-key constraint was violated while saving (e.g. a concurrent request won a race that the
/// handler's pre-check could not see). Handlers map it to their business error.
/// </summary>
public sealed class ConstraintViolationException : Exception
{
    public ConstraintViolationException()
    {
    }

    public ConstraintViolationException(string message)
        : base(message)
    {
    }

    public ConstraintViolationException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public ConstraintViolationException(ConstraintViolationKind kind, string? constraintName, Exception innerException)
        : base($"Database constraint violated ({kind}): {constraintName}", innerException)
    {
        Kind = kind;
        ConstraintName = constraintName;
    }

    public ConstraintViolationKind Kind { get; }

    public string? ConstraintName { get; }
}
