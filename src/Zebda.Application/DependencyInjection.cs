using Microsoft.Extensions.DependencyInjection;
using Zebda.Application.Cart;
using Zebda.Application.Cart.Contracts;
using Zebda.Application.Gamification;
using Zebda.Application.Gamification.Admin;
using Zebda.Application.Gamification.Groups;
using Zebda.Application.Identity;
using Zebda.Application.Identity.Contracts;
using Zebda.Application.Ordering;
using Zebda.Application.Platform.Contracts;
using Zebda.Application.Platform.Settings;
using Zebda.Application.Pricing;
using Zebda.Application.Pricing.Badges;
using Zebda.Application.Pricing.Contracts;
using Zebda.Application.Pricing.Quotes;
using Zebda.Application.Rewards;
using Zebda.Application.Rewards.Contracts;
using Zebda.Domain.Gamification.Campaigns;

namespace Zebda.Application;

public static class DependencyInjection
{
    /// <summary>Application services that are not handlers (handlers and validators are registered by scanning).</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddIdentityApplication();
        services.AddScoped<IAppSettings, AppSettings>();
        services.AddScoped<ICartQuoteCalculator, CartQuoteCalculator>();
        services.AddScoped<CartPricer>();
        services.AddScoped<ICartCheckout, CartCheckout>();
        services.AddScoped<IOrderLineEvaluator, OrderLineEvaluator>();
        services.AddScoped<ICartTransfer, CartTransfer>();
        services.AddScoped<IAccountDeletionBlocker, OrderDeletionBlocker>();
        services.AddScoped<IAccountDeletionBlocker, GroupDeletionBlocker>();
        services.AddScoped<IPromotionBadgeProvider, PromotionBadgeProvider>();
        services.AddScoped<IRewardLedger, RewardLedger>();
        services.AddSingleton<IPromoCodeGenerator, Pricing.Admin.PromoCodeGenerator>();
        services.AddSingleton<ICampaignType, GroupOrderCampaignType>();
        services.AddScoped<CampaignChecker>();
        services.AddSingleton<IInviteCodeGenerator, InviteCodeGenerator>();
        services.AddScoped<GroupLocker>();
        services.AddScoped<GroupCloser>();
        services.AddScoped<JoinFactsReader>();
        services.AddScoped<GroupPricer>();
        services.AddScoped<GroupViewBuilder>();
        return services;
    }
}
