namespace Zebda.Application.Abstractions;

/// <summary>Handles a state-changing use case. Registered automatically by assembly scanning.</summary>
public interface ICommandHandler<in TCommand, TResult>
{
    Task<TResult> HandleAsync(TCommand command, CancellationToken cancellationToken);
}
