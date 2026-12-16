using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Zebda.Infrastructure.Notifications;

/// <summary>Notifications module (P4 Part B). B1: configuration only; senders, handlers and the purge job follow.</summary>
internal static class NotificationsInfrastructure
{
    public static IServiceCollection AddNotificationsInfrastructure(this IServiceCollection services, bool runtimeServices)
    {
        var options = services.AddOptions<NotificationsOptions>().BindConfiguration(NotificationsOptions.SectionName);
        if (runtimeServices)
        {
            services.AddSingleton<IValidateOptions<NotificationsOptions>, NotificationsOptionsValidator>();
            options.ValidateOnStart();
        }

        return services;
    }
}
