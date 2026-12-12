using Microsoft.Extensions.DependencyInjection;
using Zebda.Application.Identity;
using Zebda.Application.Platform.Contracts;
using Zebda.Application.Platform.Settings;
using Zebda.Application.Pricing;
using Zebda.Application.Pricing.Badges;
using Zebda.Application.Pricing.Contracts;
using Zebda.Application.Pricing.Quotes;

namespace Zebda.Application;

public static class DependencyInjection
{
    /// <summary>Application services that are not handlers (handlers and validators are registered by scanning).</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddIdentityApplication();
        services.AddScoped<IAppSettings, AppSettings>();
        services.AddScoped<ICartQuoteCalculator, CartQuoteCalculator>();
        services.AddScoped<IPromotionBadgeProvider, PromotionBadgeProvider>();
        services.AddSingleton<IPromoCodeGenerator, Pricing.Admin.PromoCodeGenerator>();
        return services;
    }
}
