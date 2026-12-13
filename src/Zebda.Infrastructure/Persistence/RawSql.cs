using System.Data;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

namespace Zebda.Infrastructure.Persistence;

/// <summary>
/// Parameterised SQL on the context's connection (and current transaction) for statements EF cannot express
/// (conditional <c>UPDATE … RETURNING</c>, <c>LATERAL</c> card projections, trigram ranking).
/// </summary>
internal static class RawSql
{
    public static Task<List<T>> QueryAsync<T>(
        ZebdaDbContext dbContext,
        string sql,
        IEnumerable<NpgsqlParameter> parameters,
        Func<DbDataReader, T> map,
        CancellationToken cancellationToken) =>
        WithCommandAsync(dbContext, sql, parameters, async command =>
        {
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            var rows = new List<T>();
            while (await reader.ReadAsync(cancellationToken))
            {
                rows.Add(map(reader));
            }

            return rows;
        }, cancellationToken);

    /// <summary>Runs a statement without a result set; returns the number of rows affected.</summary>
    public static Task<int> ExecuteAsync(ZebdaDbContext dbContext, string sql, IEnumerable<NpgsqlParameter> parameters, CancellationToken cancellationToken) =>
        WithCommandAsync(dbContext, sql, parameters, command => command.ExecuteNonQueryAsync(cancellationToken), cancellationToken);

    /// <summary>Escapes <c>\</c>, <c>%</c> and <c>_</c> for <c>LIKE … ESCAPE '\'</c>.</summary>
    public static string EscapeLike(string value) =>
        value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("%", "\\%", StringComparison.Ordinal).Replace("_", "\\_", StringComparison.Ordinal);

    public static T? GetNullable<T>(this DbDataReader reader, int ordinal)
        where T : struct =>
        reader.IsDBNull(ordinal) ? null : reader.GetFieldValue<T>(ordinal);

    public static string? GetNullableString(this DbDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);

    private static async Task<T> WithCommandAsync<T>(
        ZebdaDbContext dbContext,
        string sql,
        IEnumerable<NpgsqlParameter> parameters,
        Func<DbCommand, Task<T>> run,
        CancellationToken cancellationToken)
    {
        var connection = dbContext.Database.GetDbConnection();
        var opened = connection.State != ConnectionState.Open;
        if (opened)
        {
            await dbContext.Database.OpenConnectionAsync(cancellationToken);
        }

        try
        {
            await using var command = connection.CreateCommand();
#pragma warning disable CA2100 // SQL text is built from constants; every value is a parameter.
            command.CommandText = sql;
#pragma warning restore CA2100
            command.Transaction = dbContext.Database.CurrentTransaction?.GetDbTransaction();
            foreach (var parameter in parameters)
            {
                command.Parameters.Add(parameter);
            }

            return await run(command);
        }
        finally
        {
            if (opened)
            {
                await dbContext.Database.CloseConnectionAsync();
            }
        }
    }
}
