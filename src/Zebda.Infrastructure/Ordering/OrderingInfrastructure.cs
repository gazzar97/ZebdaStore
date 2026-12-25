using Microsoft.Extensions.DependencyInjection;
using Zebda.Application.Ordering.Abstractions;
using Zebda.Application.Ordering.Contracts;
using Zebda.Infrastructure.Ordering.Persistence;

namespace Zebda.Infrastructure.Ordering;

internal static class OrderingInfrastructure
{
    public static IServiceCollection AddOrderingInfrastructure(this IServiceCollection services)
    {
        services.AddScoped<IOrderRepository, OrderRepository>();
        services.AddScoped<IOrderNumberGenerator, OrderNumberGenerator>();
        services.AddScoped<ICustomerOrderHistory, CustomerOrderHistory>();
        services.AddScoped<IOrderReferences, OrderReferences>();
        services.AddScoped<IOrderStatusReader, OrderStatusReader>();
        services.AddScoped<ICustomerOrderStats, CustomerOrderStatsReader>();
        return services;
    }
}
