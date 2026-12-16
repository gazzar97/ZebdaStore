using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Zebda.Application.Catalog.Abstractions;
using Zebda.Application.Catalog.Browse;
using Zebda.Application.Catalog.Contracts;
using Zebda.Application.Catalog.Images;
using Zebda.Infrastructure.Catalog.Contracts;
using Zebda.Infrastructure.Catalog.Images;
using Zebda.Infrastructure.Catalog.Persistence;
using Zebda.Infrastructure.Catalog.Queries;
using Zebda.Infrastructure.Catalog.Seeding;

namespace Zebda.Infrastructure.Catalog;

internal static class CatalogInfrastructure
{
    public static IServiceCollection AddCatalogInfrastructure(this IServiceCollection services, IConfiguration configuration, bool runtimeServices)
    {
        var home = services.AddOptions<CatalogHomeOptions>().BindConfiguration(CatalogHomeOptions.SectionName);
        var images = services.AddOptions<CatalogImagesOptions>().BindConfiguration(CatalogImagesOptions.SectionName);
        services.AddOptions<CatalogDemoOptions>().BindConfiguration(CatalogDemoOptions.SectionName);

        if (runtimeServices)
        {
            home.ValidateDataAnnotations().ValidateOnStart();
            images.ValidateDataAnnotations().ValidateOnStart();
        }

        services.AddScoped<ICategoryRepository, CategoryRepository>();
        services.AddScoped<IProductRepository, ProductRepository>();
        services.AddScoped<IProductVariantRepository, ProductVariantRepository>();
        services.AddScoped<ICategoryTreeLock, CategoryTreeLock>();
        services.AddScoped<IStockLedger, StockLedger>();
        services.AddScoped<ICatalogAdminReader, CatalogAdminReader>();
        services.AddScoped<ICatalogVariantReader, CatalogVariantReader>();
        services.AddScoped<ICatalogLookup, CatalogLookup>();
        services.AddScoped<IOrderStock, OrderStock>();
        services.AddScoped<IImageStore, DbImageStore>();
        services.AddSingleton<IImageProcessor, SkiaImageProcessor>();
        services.AddScoped<CatalogDemoSeeder>();

        if (runtimeServices && configuration.GetSection(CatalogDemoOptions.SectionName).Get<CatalogDemoOptions>()?.Seed == true)
        {
            services.AddHostedService<CatalogDemoSeedHostedService>();
        }

        return services;
    }
}
