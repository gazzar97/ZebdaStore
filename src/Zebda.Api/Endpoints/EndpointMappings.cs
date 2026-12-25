using Hangfire;
using Hangfire.Dashboard;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Scalar.AspNetCore;
using Zebda.Api.Endpoints.Cart;
using Zebda.Api.Endpoints.Catalog;
using Zebda.Api.Endpoints.Gamification;
using Zebda.Api.Endpoints.Identity;
using Zebda.Api.Endpoints.Notifications;
using Zebda.Api.Endpoints.Ordering;
using Zebda.Api.Endpoints.Platform;
using Zebda.Api.Endpoints.Pricing;
using Zebda.Api.Endpoints.Rewards;

namespace Zebda.Api.Endpoints;

public static class EndpointMappings
{
    public const string ReadyTag = "ready";

    /// <summary>Maps health, OpenAPI, Scalar (non-production), Hangfire dashboard (Development) and <c>/api/v1</c>.</summary>
    public static WebApplication MapZebdaEndpoints(this WebApplication app, bool runtimeServices)
    {
        ArgumentNullException.ThrowIfNull(app);

        app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false })
            .DisableRateLimiting();
        app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains(ReadyTag) })
            .DisableRateLimiting();

        app.MapOpenApi();
        if (!app.Environment.IsProduction())
        {
            app.MapScalarApiReference();
        }

        if (runtimeServices && app.Environment.IsDevelopment())
        {
            app.MapHangfireDashboard("/hangfire", new DashboardOptions
            {
                Authorization = [new DevelopmentDashboardAuthorizationFilter()],
            });
        }

        var api = app.MapGroup("/api/v1");
        api.MapPingEndpoints();
        api.MapAuthEndpoints();
        api.MapProfileEndpoints();
        api.MapAddressEndpoints();
        api.MapDeviceEndpoints();
        api.MapNotificationEndpoints();
        api.MapRewardEndpoints();
        api.MapAdminAuthEndpoints();
        api.MapAdminUserEndpoints();
        api.MapAdminRoleEndpoints();
        api.MapAuditLogEndpoints();
        api.MapCatalogEndpoints();
        api.MapImageEndpoints();
        api.MapAdminCategoryEndpoints();
        api.MapAdminProductEndpoints();
        api.MapAdminVariantEndpoints();
        api.MapAdminImageEndpoints();
        api.MapCartEndpoints();
        api.MapAdminPricingEndpoints();
        api.MapOrderEndpoints();
        api.MapCampaignEndpoints();
        api.MapGroupOrderEndpoints();
        api.MapAdminOrderEndpoints();
        api.MapAdminCustomerEndpoints();
        api.MapAdminCustomerOrderEndpoints();
        api.MapAdminRewardEndpoints();
        api.MapAdminSettingsEndpoints();
        api.MapAdminCampaignEndpoints();

        foreach (var contributor in app.Services.GetServices<IApiEndpointsContributor>())
        {
            contributor.MapEndpoints(api);
        }

        return app;
    }

    /// <summary>The dashboard is mapped only in Development (local Docker Compose), so every request is allowed.</summary>
    private sealed class DevelopmentDashboardAuthorizationFilter : IDashboardAuthorizationFilter
    {
        public bool Authorize(DashboardContext context) => true;
    }
}
