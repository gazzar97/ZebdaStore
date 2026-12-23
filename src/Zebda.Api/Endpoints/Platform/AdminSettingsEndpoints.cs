using Zebda.Api.Http;
using Zebda.Api.Http.Auth;
using Zebda.Application.Abstractions;
using Zebda.Application.Common;
using Zebda.Application.Identity.Contracts;
using Zebda.Application.Platform.Settings;
using Zebda.Domain.Common;

namespace Zebda.Api.Endpoints.Platform;

/// <summary>Admin settings (docs/06 §3.6, A13): each section is one resource with its own version (<c>"0"</c> = default).</summary>
public static class AdminSettingsEndpoints
{
    public const string Tag = "AdminSettings";

    public static IEndpointRouteBuilder MapAdminSettingsEndpoints(this IEndpointRouteBuilder api)
    {
        var settings = api.MapGroup("/admin/settings").WithTags(Tag);

        settings.MapGet("/", async (IQueryHandler<AdminGetSettingsQuery, AdminSettingsResponse> handler, CancellationToken cancellationToken) =>
                TypedResults.Ok(await handler.HandleAsync(new AdminGetSettingsQuery(), cancellationToken)))
            .WithName("AdminGetSettings")
            .WithSummary("إعدادات المتجر")
            .RequireAdmin(Permissions.SettingsRead)
            .Produces<AdminSettingsResponse>()
            .ProducesAdminProblems();

        MapUpdate<DeliverySettingsRequest, DeliverySettingsResponse>(settings, "/delivery", "AdminUpdateDeliverySettings", "تعديل إعدادات التوصيل والحد الأدنى للطلب");
        MapUpdate<DiscountCapSettingsRequest, DiscountCapSettingsResponse>(settings, "/discount-cap", "AdminUpdateDiscountCapSettings", "تعديل الحد الأقصى للخصم");
        MapUpdate<OtpSettingsRequest, OtpSettingsResponse>(settings, "/otp", "AdminUpdateOtpSettings", "تعديل إعدادات رمز التحقق");
        MapUpdate<RewardsSettingsRequest, RewardsSettingsResponse>(settings, "/rewards", "AdminUpdateRewardsSettings", "تعديل إعدادات المكافآت");
        return api;
    }

    private static void MapUpdate<TRequest, TResponse>(RouteGroupBuilder settings, string route, string name, string summary) =>
        settings.MapPut(route, async (TRequest request, HttpContext http, ICommandHandler<UpdateSettingCommand<TRequest>, Result<Versioned<TResponse>>> handler, CancellationToken cancellationToken) =>
            {
                if (!http.Request.TryGetIfMatch(out var version, out var problem))
                {
                    return problem!;
                }

                return (await handler.HandleAsync(new UpdateSettingCommand<TRequest>(version, request), cancellationToken)).ToVersionedResult(http);
            })
            .WithName(name)
            .WithIfMatch()
            .WithSummary(summary)
            .RequireAdmin(Permissions.SettingsWrite)
            .WithValidation<TRequest>()
            .Produces<TResponse>()
            .ProducesAdminProblems()
            .ProducesPreconditionProblems();
}
