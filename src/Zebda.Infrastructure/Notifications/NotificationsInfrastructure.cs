using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Zebda.Application.Notifications.Abstractions;
using Zebda.Infrastructure.Notifications.Persistence;

namespace Zebda.Infrastructure.Notifications;

/// <summary>
/// Notifications module (P4 Part B): options (B1), the push sender chosen by <c>Notifications:Push:Provider</c> (B2),
/// the repository and the purge job (B3).
/// </summary>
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

        services.AddScoped<INotificationRepository, NotificationRepository>();
        services.AddScoped<PurgeNotificationsJob>();

        services.AddSingleton<ConsolePushSender>();

        // The credential is a singleton built on the first send; it caches the access token for every FcmPushSender.
        services.AddSingleton<IFcmAccessTokenSource, GoogleFcmAccessTokenSource>();
        services.AddHttpClient<FcmPushSender>((sp, client) =>
        {
            client.BaseAddress = new Uri(FcmPushSender.BaseAddress);
            client.Timeout = TimeSpan.FromSeconds(sp.GetRequiredService<IOptions<NotificationsOptions>>().Value.Push.Fcm.TimeoutSeconds);
        });

        // Chosen when resolved (not at registration), so test hosts and settings overrides apply.
        services.AddTransient<IPushSender>(sp =>
            string.Equals(sp.GetRequiredService<IOptions<NotificationsOptions>>().Value.Push.Provider, PushOptions.FcmProvider, StringComparison.OrdinalIgnoreCase)
                ? sp.GetRequiredService<FcmPushSender>()
                : sp.GetRequiredService<ConsolePushSender>());

        return services;
    }
}
