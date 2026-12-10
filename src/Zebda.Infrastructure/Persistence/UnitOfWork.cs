using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using Zebda.Application.Abstractions;

namespace Zebda.Infrastructure.Persistence;

/// <summary><see cref="IUnitOfWork"/> over the request's <see cref="ZebdaDbContext"/>; nested transactions join the outer one.</summary>
internal sealed class UnitOfWork(ZebdaDbContext dbContext) : IUnitOfWork
{
    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new ConcurrencyConflictException("The row was changed by another request.", ex);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation or PostgresErrorCodes.ForeignKeyViolation } pg)
        {
            var kind = pg.SqlState == PostgresErrorCodes.UniqueViolation ? ConstraintViolationKind.Unique : ConstraintViolationKind.ForeignKey;
            throw new ConstraintViolationException(kind, pg.ConstraintName, ex);
        }
    }

    public async Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken cancellationToken)
    {
        if (dbContext.Database.CurrentTransaction is not null)
        {
            return JoinedTransaction.Instance;
        }

        var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        return new OwnedTransaction(transaction);
    }

    private sealed class OwnedTransaction(IDbContextTransaction transaction) : IUnitOfWorkTransaction
    {
        public Task CommitAsync(CancellationToken cancellationToken) => transaction.CommitAsync(cancellationToken);

        public ValueTask DisposeAsync() => transaction.DisposeAsync();
    }

    private sealed class JoinedTransaction : IUnitOfWorkTransaction
    {
        public static readonly JoinedTransaction Instance = new();

        public Task CommitAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
