using Microsoft.Extensions.DependencyInjection;
using Zebda.Application.Pricing;
using Zebda.Infrastructure.Pricing.Persistence;
using Zebda.Infrastructure.Pricing.Queries;

namespace Zebda.Infrastructure.Pricing;

internal static class PricingInfrastructure
{
    public static IServiceCollection AddPricingInfrastructure(this IServiceCollection services)
    {
        services.AddScoped<IPromotionRepository, PromotionRepository>();
        services.AddScoped<IPromoCodeRepository, PromoCodeRepository>();
        services.AddScoped<IPromotionReader, PromotionReader>();
        services.AddScoped<IPromoCodeReader, PromoCodeReader>();
        services.AddScoped<IPricingAdminReader, PricingAdminReader>();
        services.AddScoped<PricingAdminMapper>();
        return services;
    }
}
