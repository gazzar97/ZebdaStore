using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Application.Catalog.Abstractions;
using Zebda.Application.Catalog.Images;
using Zebda.Infrastructure.Catalog.Seeding;

namespace Zebda.Api.IntegrationTests.Catalog;

/// <summary>AC 21: the demo catalog seeder (own databases, so the shared catalog stays non-demo).</summary>
[Collection(ApiCollection.Name)]
public class CatalogDemoSeedTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<long> ScalarAsync(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(Ct);
        await using var command = new NpgsqlCommand(sql, connection);
        return Convert.ToInt64(await command.ExecuteScalarAsync(Ct), System.Globalization.CultureInfo.InvariantCulture);
    }

    private static Task<long> CountAsync(string connectionString, string tableAndWhere) => ScalarAsync(connectionString, "SELECT count(*) FROM catalog." + tableAndWhere);

    private static async Task<string> FingerprintAsync(string connectionString) =>
        string.Join(
            '/',
            await CountAsync(connectionString, "categories"),
            await CountAsync(connectionString, "products"),
            await CountAsync(connectionString, "product_variants"),
            await CountAsync(connectionString, "images"),
            await CountAsync(connectionString, "image_renditions"),
            await CountAsync(connectionString, "stock_movements"),
            await ScalarAsync(connectionString, "SELECT coalesce(sum(stock_qty), 0) FROM catalog.product_variants"));

    [Fact]
    public async Task EmptyDatabase_IsSeededOnce_WithTheMinimumCounts()
    {
        var connection = await factory.CreateDatabaseAsync("zebda_demo_seed");
        await using var app = factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("ConnectionStrings:Zebda", connection);
            b.UseSetting("Catalog:Demo:Seed", "true");
        });
        var client = app.CreateClient();

        var deadline = DateTime.UtcNow.AddSeconds(90);
        while (await CountAsync(connection, "products") == 0 && DateTime.UtcNow < deadline)
        {
            await Task.Delay(500, Ct);
        }

        // The seed is one transaction: once products are visible, everything is.
        (await CountAsync(connection, "categories WHERE parent_id IS NULL")).ShouldBeGreaterThanOrEqualTo(8);
        (await ScalarAsync(connection, "SELECT count(*) FROM catalog.categories c JOIN catalog.categories p ON p.id = c.parent_id WHERE p.parent_id IS NULL")).ShouldBeGreaterThanOrEqualTo(15);
        (await ScalarAsync(connection, "SELECT count(*) FROM catalog.categories c JOIN catalog.categories p ON p.id = c.parent_id WHERE p.parent_id IS NOT NULL")).ShouldBeGreaterThanOrEqualTo(3);
        (await CountAsync(connection, "categories WHERE NOT is_active")).ShouldBeGreaterThanOrEqualTo(1);
        (await CountAsync(connection, "products")).ShouldBeGreaterThanOrEqualTo(60);
        (await CountAsync(connection, "products WHERE NOT is_active")).ShouldBeGreaterThanOrEqualTo(2);
        (await CountAsync(connection, "product_variants")).ShouldBeGreaterThanOrEqualTo(100);
        (await CountAsync(connection, "product_variants WHERE sale_price IS NOT NULL AND (sale_starts_at IS NULL OR sale_starts_at <= now()) AND (sale_ends_at IS NULL OR sale_ends_at > now())"))
            .ShouldBeGreaterThanOrEqualTo(10);
        (await CountAsync(connection, "product_variants WHERE sale_price IS NOT NULL AND sale_starts_at > now()")).ShouldBeGreaterThanOrEqualTo(1);
        (await CountAsync(connection, "product_variants WHERE stock_qty BETWEEN 1 AND low_stock_threshold")).ShouldBeGreaterThanOrEqualTo(5);
        (await CountAsync(connection, "product_variants WHERE stock_qty = 0")).ShouldBeGreaterThanOrEqualTo(5);
        (await CountAsync(connection, "products p WHERE NOT EXISTS (SELECT 1 FROM catalog.product_images i WHERE i.product_id = p.id)")).ShouldBe(0);
        (await CountAsync(connection, "images i WHERE (SELECT count(*) FROM catalog.image_renditions r WHERE r.image_id = i.id) <> 3")).ShouldBe(0);
        (await ScalarAsync(
            connection,
            """
            SELECT count(*) FROM catalog.product_variants v
            WHERE v.stock_qty <> coalesce((SELECT sum(m.delta) FROM catalog.stock_movements m WHERE m.variant_id = v.id AND m.reason = 'Restock' AND m.admin_user_id IS NULL), 0)
            """)).ShouldBe(0);
        (await CountAsync(connection, "stock_movements WHERE reason <> 'Restock' OR idempotency_key IS NOT NULL")).ShouldBe(0);

        var thumb = await client.GetAsync("/api/v1/products?pageSize=5", Ct);
        var cards = (await thumb.JsonAsync()).GetProperty("items").EnumerateArray().ToList();
        cards.Count.ShouldBe(5);
        foreach (var card in cards)
        {
            var image = await client.GetAsync(card.GetProperty("imageUrl").GetString(), Ct);
            image.StatusCode.ShouldBe(HttpStatusCode.OK);
            image.Content.Headers.ContentType!.MediaType.ShouldBe("image/webp");
        }

        (await client.GetAsync($"/api/v1/products?q={CatalogTestHelpers.Q("جبنه")}", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var search = await (await client.GetAsync($"/api/v1/products?q={CatalogTestHelpers.Q("جبنه")}", Ct)).JsonAsync();
        search.GetProperty("totalCount").GetInt32().ShouldBeGreaterThan(0);

        var before = await FingerprintAsync(connection);
        await using (var scope = app.Services.CreateAsyncScope())
        {
            (await scope.ServiceProvider.GetRequiredService<CatalogDemoSeeder>().SeedAsync(Ct)).ShouldBe(CatalogDemoSeedOutcome.SkippedNotEmpty);
        }

        (await FingerprintAsync(connection)).ShouldBe(before);
    }

    [Fact]
    public async Task ExistingCategory_SkipsTheSeed()
    {
        // The shared test database already has categories from other tests or gets one here.
        await (await factory.SuperAdminClientAsync()).CreateCategoryIdAsync();
        var before = await FingerprintAsync(factory.ConnectionString);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            (await scope.ServiceProvider.GetRequiredService<CatalogDemoSeeder>().SeedAsync(Ct)).ShouldBe(CatalogDemoSeedOutcome.SkippedNotEmpty);
        }

        (await FingerprintAsync(factory.ConnectionString)).ShouldBe(before);
    }

    [Fact]
    public async Task Production_SkipsWithAWarning()
    {
        var connection = await factory.CreateDatabaseAsync("zebda_demo_seed_prod");
        await using (var migrate = ZebdaApiFactory.CreateDbContext(connection))
        {
            await Microsoft.EntityFrameworkCore.RelationalDatabaseFacadeExtensions.MigrateAsync(migrate.Database, Ct);
        }

        await using var scope = factory.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        await using var db = ZebdaApiFactory.CreateDbContext(connection);
        var logger = new RecordingLogger();
        var seeder = new CatalogDemoSeeder(
            db,
            services.GetRequiredService<IImageProcessor>(),
            services.GetRequiredService<IImageStore>(),
            services.GetRequiredService<IStockLedger>(),
            new ProductionEnvironment(),
            TimeProvider.System,
            logger);

        (await seeder.SeedAsync(Ct)).ShouldBe(CatalogDemoSeedOutcome.SkippedProduction);

        logger.Entries.ShouldContain(e => e.Level == LogLevel.Warning);
        (await CountAsync(connection, "categories")).ShouldBe(0);
    }

    private sealed class ProductionEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Production;

        public string ApplicationName { get; set; } = "Zebda.Api";

        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;

        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private sealed class RecordingLogger : ILogger<CatalogDemoSeeder>
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Entries.Add((logLevel, formatter(state, exception)));
    }
}
