namespace Zebda.Application.Abstractions;

/// <summary>Handles a read-only use case. Registered automatically by assembly scanning.</summary>
public interface IQueryHandler<in TQuery, TResult>
{
    Task<TResult> HandleAsync(TQuery query, CancellationToken cancellationToken);
}
