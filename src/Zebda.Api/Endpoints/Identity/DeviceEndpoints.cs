using Zebda.Api.Http;
using Zebda.Api.Http.Auth;
using Zebda.Application.Abstractions;
using Zebda.Application.Identity.Profile;
using Zebda.Domain.Common;

namespace Zebda.Api.Endpoints.Identity;

/// <summary><c>PUT /me/devices/current</c> (docs/06 §2.2); allowed with an incomplete profile.</summary>
public static class DeviceEndpoints
{
    public static IEndpointRouteBuilder MapDeviceEndpoints(this IEndpointRouteBuilder api)
    {
        api.MapPut("/me/devices/current", async (RegisterDeviceRequest request, HttpContext http, ICommandHandler<RegisterDeviceCommand, Result> handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(new RegisterDeviceCommand(http.User.GetSubjectId()!.Value, request), cancellationToken)).ToHttpResult())
            .WithTags(ProfileEndpoints.Tag)
            .WithName("RegisterCurrentDevice")
            .WithSummary("تسجيل الجهاز الحالي ورمز الإشعارات")
            .RequireCustomer(requireCompleteProfile: false)
            .WithValidation<RegisterDeviceRequest>()
            .Produces(StatusCodes.Status204NoContent)
            .ProducesCustomerProblems();

        return api;
    }
}
