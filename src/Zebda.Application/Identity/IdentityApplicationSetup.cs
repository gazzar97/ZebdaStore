using Microsoft.Extensions.DependencyInjection;
using Zebda.Application.Identity.Admin;
using Zebda.Application.Identity.Auth;
using Zebda.Application.Identity.Contracts;
using Zebda.Application.Platform.Contracts;

namespace Zebda.Application.Identity;

internal static class IdentityApplicationSetup
{
    public static IServiceCollection AddIdentityApplication(this IServiceCollection services)
    {
        services.AddScoped<IIdentityAccessGuard, IdentityAccessGuard>();
        services.AddScoped<PiiMasking>();
        services.AddSingleton<ITemporaryPasswordGenerator, TemporaryPasswordGenerator>();
        services.AddSingleton<IOtpSettingsDefaults, OtpSettingsDefaults>();
        services.AddScoped<CustomerSessionStarter>();
        services.AddSingleton<CustomerDummyPasswordHash>();
        return services;
    }
}
