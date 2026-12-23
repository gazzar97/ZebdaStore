using Microsoft.Extensions.DependencyInjection;
using Zebda.Application.Rewards.Abstractions;
using Zebda.Application.Rewards.Contracts;
using Zebda.Infrastructure.Rewards.Jobs;
using Zebda.Infrastructure.Rewards.Persistence;

namespace Zebda.Infrastructure.Rewards;

internal static class RewardsInfrastructure
{
    public static IServiceCollection AddRewardsInfrastructure(this IServiceCollection services)
    {
        services.AddScoped<IRewardAccountRepository, RewardAccountRepository>();
        services.AddScoped<IRewardCreditReader, RewardCreditReader>();
        services.AddScoped<IRewardQueries, RewardQueries>();
        services.AddScoped<ExpireRewardCreditJob>();
        services.AddScoped<ReconcileRewardBalancesJob>();
        return services;
    }
}
