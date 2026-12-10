using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Zebda.Infrastructure.Persistence;

/// <summary>
/// Used by <c>dotnet ef migrations add</c>. Generating migrations does not connect to the database;
/// set <c>ZEBDA_DESIGN_CONNECTION</c> to run commands that do (e.g. <c>database update</c>).
/// </summary>
public sealed class ZebdaDesignTimeDbContextFactory : IDesignTimeDbContextFactory<ZebdaDbContext>
{
    public ZebdaDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ZEBDA_DESIGN_CONNECTION")
            ?? "Host=localhost;Database=zebda_design";

        var builder = new DbContextOptionsBuilder<ZebdaDbContext>();
        ZebdaDbContext.ConfigureNpgsql(builder, connectionString);
        return new ZebdaDbContext(builder.Options);
    }
}
