using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SkiaSharp;
using Zebda.Application.Catalog.Abstractions;
using Zebda.Application.Catalog.Images;
using Zebda.Domain.Catalog;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Catalog.Seeding;

/// <summary>Section <c>Catalog:Demo</c> (D-042).</summary>
public sealed class CatalogDemoOptions
{
    public const string SectionName = "Catalog:Demo";

    /// <summary>Seeds the demo catalog into an empty catalog; ignored (warning) in Production.</summary>
    public bool Seed { get; set; }
}

/// <summary>What one run of <see cref="CatalogDemoSeeder"/> did.</summary>
public enum CatalogDemoSeedOutcome
{
    Seeded,
    SkippedProduction,
    SkippedNotEmpty,
}

/// <summary>
/// Demo catalog (docs/05 §7, D-042): categories, products, variants, generated placeholder images (real WebP
/// renditions through <see cref="IImageProcessor"/>) and <c>Restock</c> stock movements, in one transaction; only into an
/// empty catalog and never in Production.
/// </summary>
public sealed partial class CatalogDemoSeeder(
    ZebdaDbContext dbContext,
    IImageProcessor imageProcessor,
    IImageStore imageStore,
    IStockLedger stockLedger,
    IHostEnvironment environment,
    TimeProvider timeProvider,
    ILogger<CatalogDemoSeeder> logger)
{
    private const int ImageSide = 800;
    private const string LockName = "catalog:demo-seed";

    public async Task<CatalogDemoSeedOutcome> SeedAsync(CancellationToken cancellationToken)
    {
        if (environment.IsProduction())
        {
            LogProduction(logger);
            return CatalogDemoSeedOutcome.SkippedProduction;
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        await AdvisoryLockKeys.AcquireAsync(dbContext, LockName, cancellationToken);
        if (await dbContext.Categories.AnyAsync(cancellationToken))
        {
            LogNotEmpty(logger);
            return CatalogDemoSeedOutcome.SkippedNotEmpty;
        }

        var data = CatalogDemoData.Load();
        var now = timeProvider.GetUtcNow();
        var images = new Dictionary<string, Guid>(StringComparer.Ordinal);
        var categories = new Dictionary<string, (Guid Id, float Hue)>(StringComparer.Ordinal);

        for (var i = 0; i < data.Categories.Count; i++)
        {
            await AddCategoryAsync(data.Categories[i], parentId: null, data.Categories[i].Hue ?? 0, i, withImage: true, categories, images, now, cancellationToken);
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        var stock = new List<(Guid VariantId, int Quantity)>();
        var variantCount = 0;
        for (var i = 0; i < data.Products.Count; i++)
        {
            var demo = data.Products[i];
            var (categoryId, hue) = categories[demo.Category];
            var product = Product.Create(demo.Name, demo.Description, categoryId, now);
            var imageIds = new List<Guid>();
            for (var n = 0; n < Math.Max(1, demo.Images ?? 1); n++)
            {
                imageIds.Add(await AddImageAsync((hue + (i * 37) + (n * 120)) % 360, variant: i + n, images, cancellationToken));
            }

            Ensure(product.SetImages(imageIds).IsSuccess, demo.Name);
            dbContext.Products.Add(product);

            for (var v = 0; v < demo.Variants.Count; v++)
            {
                var spec = demo.Variants[v];
                var variant = ProductVariant.Create(
                    product.Id,
                    spec.Name,
                    Sku.Normalize(spec.Sku) ?? throw new InvalidOperationException($"Invalid demo SKU {spec.Sku}."),
                    spec.Price,
                    spec.SalePrice,
                    spec.SaleStartsInDays is { } starts ? now.AddDays(starts) : null,
                    spec.SaleEndsInDays is { } ends ? now.AddDays(ends) : null,
                    ProductVariant.DefaultLowStockThreshold,
                    spec.MaxPerOrder,
                    v,
                    now);
                Ensure(variant.IsSuccess, spec.Sku);
                if (spec.Inactive)
                {
                    variant.Value.Deactivate(now);
                }

                dbContext.ProductVariants.Add(variant.Value);
                variantCount++;
                if (spec.Stock > 0)
                {
                    stock.Add((variant.Value.Id, spec.Stock));
                }
            }

            if (!demo.Inactive)
            {
                Ensure(product.Activate(demo.Variants.Any(v => !v.Inactive), now).IsSuccess, demo.Name);
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        foreach (var (variantId, quantity) in stock)
        {
            _ = await stockLedger.TryApplyAsync(variantId, quantity, StockMovementReason.Restock, note: null, referenceId: null, adminUserId: null, cancellationToken)
                ?? throw new InvalidOperationException("Demo restock failed.");
        }

        await transaction.CommitAsync(cancellationToken);
        LogSeeded(logger, categories.Count, data.Products.Count, variantCount, images.Count);
        return CatalogDemoSeedOutcome.Seeded;
    }

    private async Task AddCategoryAsync(
        DemoCategory demo,
        Guid? parentId,
        float hue,
        int sortOrder,
        bool withImage,
        Dictionary<string, (Guid Id, float Hue)> categories,
        Dictionary<string, Guid> images,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        Guid? imageId = withImage ? await AddImageAsync(hue, variant: sortOrder, images, cancellationToken) : null;
        var category = Category.Create(demo.Name, demo.Slug, parentId, imageId, sortOrder, now);
        if (demo.Inactive)
        {
            category.Deactivate(now);
        }

        dbContext.Categories.Add(category);
        categories.Add(demo.Key, (category.Id, hue));

        var children = demo.Children ?? [];
        for (var i = 0; i < children.Count; i++)
        {
            await AddCategoryAsync(children[i], category.Id, (hue + ((i + 1) * 12)) % 360, i, withImage: parentId is null, categories, images, now, cancellationToken);
        }
    }

    /// <summary>A plain tonal placeholder (background + soft disc, no text) through the real image pipeline.</summary>
    private async Task<Guid> AddImageAsync(float hue, int variant, Dictionary<string, Guid> images, CancellationToken cancellationToken)
    {
        var png = RenderPlaceholder(hue, variant);
        var key = Convert.ToHexString(SHA256.HashData(png));
        if (images.TryGetValue(key, out var existing))
        {
            return existing;
        }

        var processed = await imageProcessor.ProcessAsync(png, cancellationToken);
        Ensure(processed.IsSuccess, "placeholder image");
        var now = timeProvider.GetUtcNow();
        var source = processed.Value;
        var image = CatalogImage.Create(source.SourceContentType, png.Length, SHA256.HashData(png), source.Width, source.Height, createdByAdminId: null, now);
        imageStore.Add(image, source.Renditions.Select(r => CatalogImageRendition.Create(image.Id, r.Size, r.Width, r.Height, r.Webp, now)).ToList());
        images.Add(key, image.Id);
        return image.Id;
    }

    internal static byte[] RenderPlaceholder(float hue, int variant)
    {
        var info = new SKImageInfo(ImageSide, ImageSide, SKColorType.Rgba8888, SKAlphaType.Opaque);
        using var surface = SKSurface.Create(info);
        var canvas = surface.Canvas;
        canvas.Clear(SKColor.FromHsv(hue, 18 + (variant % 5 * 3), 96));
        using var disc = new SKPaint { Color = SKColor.FromHsv(hue, 45 + (variant % 4 * 5), 82), IsAntialias = true };
        canvas.DrawCircle(ImageSide / 2f, ImageSide / 2f, (ImageSide * 0.28f) + (variant % 7 * 6), disc);
        using var image = surface.Snapshot();
        using var encoded = image.Encode(SKEncodedImageFormat.Png, 100);
        return encoded.ToArray();
    }

    private static void Ensure(bool condition, string what)
    {
        if (!condition)
        {
            throw new InvalidOperationException($"Invalid demo catalog data: {what}.");
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Catalog:Demo:Seed is ignored in Production")]
    private static partial void LogProduction(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Demo catalog skipped: the catalog is not empty")]
    private static partial void LogNotEmpty(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Demo catalog seeded: {Categories} categories, {Products} products, {Variants} variants, {Images} images")]
    private static partial void LogSeeded(ILogger logger, int categories, int products, int variants, int images);
}

/// <summary>Runs <see cref="CatalogDemoSeeder"/> in the background with retries; never blocks start-up.</summary>
public sealed partial class CatalogDemoSeedHostedService(
    IServiceProvider services,
    TimeProvider timeProvider,
    ILogger<CatalogDemoSeedHostedService> logger) : BackgroundService
{
    internal static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(10);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = services.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<CatalogDemoSeeder>().SeedAsync(stoppingToken);
                return;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogSeedFailed(logger, ex, RetryDelay.TotalSeconds);
            }

            try
            {
                await Task.Delay(RetryDelay, timeProvider, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Demo catalog seeding failed; retrying in {Seconds} s")]
    private static partial void LogSeedFailed(ILogger logger, Exception exception, double seconds);
}
