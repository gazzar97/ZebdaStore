using Microsoft.Extensions.DependencyInjection;
using Zebda.Application.Gamification;
using Zebda.Infrastructure.Gamification.Persistence;
using Zebda.Infrastructure.Gamification.Queries;

namespace Zebda.Infrastructure.Gamification;

internal static class GamificationInfrastructure
{
    public static IServiceCollection AddGamificationInfrastructure(this IServiceCollection services)
    {
        services.AddScoped<ICampaignRepository, CampaignRepository>();
        services.AddScoped<ICampaignAdminReader, CampaignAdminReader>();
        services.AddScoped<IGroupOrderRepository, GroupOrderRepository>();
        services.AddScoped<IGamificationEventLog, GamificationEventLog>();
        return services;
    }
}
