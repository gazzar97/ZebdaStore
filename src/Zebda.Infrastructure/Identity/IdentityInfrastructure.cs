using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Zebda.Application.Abstractions;
using Zebda.Application.Identity;
using Zebda.Application.Identity.Abstractions;
using Zebda.Application.Identity.Contracts;
using Zebda.Infrastructure.Identity.Jobs;
using Zebda.Infrastructure.Identity.Persistence;
using Zebda.Infrastructure.Identity.Security;
using Zebda.Infrastructure.Persistence;
using Zebda.Infrastructure.Sms;

namespace Zebda.Infrastructure.Identity;

internal static class IdentityInfrastructure
{
    public static IServiceCollection AddIdentityInfrastructure(this IServiceCollection services, bool runtimeServices)
    {
        var jwt = services.AddOptions<JwtOptions>().BindConfiguration(JwtOptions.SectionName);
        var otp = services.AddOptions<OtpOptions>().BindConfiguration(OtpOptions.SectionName);
        var lockout = services.AddOptions<AdminLockoutOptions>().BindConfiguration(AdminLockoutOptions.SectionName);
        var customerPassword = services.AddOptions<CustomerPasswordOptions>().BindConfiguration(CustomerPasswordOptions.SectionName);
        var sms = services.AddOptions<SmsOptions>().BindConfiguration(SmsOptions.SectionName);
        services.AddOptions<BootstrapAdminOptions>().BindConfiguration(BootstrapAdminOptions.SectionName);

        if (runtimeServices)
        {
            services.AddSingleton<IValidateOptions<JwtOptions>, IdentitySecretsValidator>();
            services.AddSingleton<IValidateOptions<OtpOptions>, IdentitySecretsValidator>();
            services.AddSingleton<IValidateOptions<SmsOptions>, SmsOptionsValidator>();
            jwt.ValidateDataAnnotations().ValidateOnStart();
            otp.ValidateDataAnnotations().ValidateOnStart();
            lockout.ValidateDataAnnotations().ValidateOnStart();
            customerPassword.ValidateDataAnnotations().ValidateOnStart();
            sms.ValidateOnStart();
        }

        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<AdvisoryLocks>();
        services.AddScoped<IPhoneLock>(sp => sp.GetRequiredService<AdvisoryLocks>());
        services.AddScoped<IAdminManagersLock>(sp => sp.GetRequiredService<AdvisoryLocks>());

        services.AddScoped<ICustomerRepository, CustomerRepository>();
        services.AddScoped<IOtpChallengeRepository, OtpChallengeRepository>();
        services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
        services.AddScoped<IAdminUserRepository, AdminUserRepository>();
        services.AddScoped<IAdminRoleRepository, AdminRoleRepository>();
        services.AddScoped<IAdminRefreshTokenRepository, AdminRefreshTokenRepository>();
        services.AddScoped<IAdminUserDirectory, AdminUserDirectory>();
        services.AddScoped<ICheckoutCustomerLock, CheckoutCustomerLock>();
        services.AddScoped<ICustomerLock, CustomerLock>();
        services.AddScoped<IDeviceSignals, DeviceSignals>();
        services.AddScoped<IPushTokenDirectory, PushTokenDirectory>();
        services.AddScoped<ICustomerDirectory, CustomerDirectory>();

        services.AddSingleton<JwtSigningKeyProvider>();
        services.AddSingleton<IAccessTokenIssuer, AccessTokenIssuer>();
        services.AddSingleton<IOtpCodeGenerator, OtpCodeGenerator>();
        services.AddSingleton<IOtpHasher, OtpHasher>();
        services.AddSingleton<ITokenHasher, Sha256TokenHasher>();
        services.AddSingleton<IRefreshTokenGenerator, RefreshTokenGenerator>();
        services.AddSingleton<IPasswordHasher, IdentityPasswordHasher>();
        services.AddSingleton<ISmsSender, ConsoleSmsSender>();

        services.AddScoped<AnonymiseCustomersJob>();
        services.AddScoped<PurgeOtpChallengesJob>();
        services.AddScoped<PurgeRefreshTokensJob>();
        services.AddScoped<IdentitySeeder>();

        if (runtimeServices)
        {
            services.AddHostedService<IdentitySeedHostedService>();
        }

        return services;
    }
}
