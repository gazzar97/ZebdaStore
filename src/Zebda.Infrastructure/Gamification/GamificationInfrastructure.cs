using Microsoft.Extensions.DependencyInjection;
using Zebda.Application.Gamification;
using Zebda.Application.Gamification.Contracts;
using Zebda.Application.Gamification.Groups;
using Zebda.Infrastructure.Gamification.Persistence;
using Zebda.Infrastructure.Gamification.Queries;

namespace Zebda.Infrastructure.Gamification;

internal static class GamificationInfrastructure
{
    public static IServiceCollection AddGamificationInfrastructure(this IServiceCollection services, bool runtimeServices)
    {
        var fraud = services.AddOptions<FraudOptions>().BindConfiguration(FraudOptions.SectionName);
        var groups = services.AddOptions<GroupOrderOptions>().BindConfiguration(GroupOrderOptions.SectionName);
        if (runtimeServices)
        {
            fraud.ValidateDataAnnotations().ValidateOnStart();
            groups.ValidateDataAnnotations().ValidateOnStart();
        }

        services.AddScoped<ICampaignRepository, CampaignRepository>();
        services.AddScoped<ICampaignAdminReader, CampaignAdminReader>();
        services.AddScoped<IGroupOrderRepository, GroupOrderRepository>();
        services.AddScoped<IGroupDataReader, GroupDataReader>();
        services.AddScoped<IGroupViewReader, GroupViewReader>();
        services.AddScoped<IActiveCampaigns, ActiveCampaigns>();
        services.AddScoped<IGamificationEventLog, GamificationEventLog>();
        return services;
    }
}
