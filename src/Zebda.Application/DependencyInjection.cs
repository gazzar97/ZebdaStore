using Microsoft.Extensions.DependencyInjection;
using Zebda.Application.Identity;

namespace Zebda.Application;

public static class DependencyInjection
{
    /// <summary>Application services that are not handlers (handlers and validators are registered by scanning).</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddIdentityApplication();
        return services;
    }
}
