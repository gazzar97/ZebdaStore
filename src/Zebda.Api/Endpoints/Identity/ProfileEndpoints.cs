using Zebda.Api.Http;
using Zebda.Api.Http.Auth;
using Zebda.Application.Abstractions;
using Zebda.Application.Identity.Profile;
using Zebda.Domain.Common;

namespace Zebda.Api.Endpoints.Identity;

/// <summary>Customer profile (docs/06 §2.2). Allowed with an incomplete profile.</summary>
public static class ProfileEndpoints
{
    public const string Tag = "Profile";

    public static IEndpointRouteBuilder MapProfileEndpoints(this IEndpointRouteBuilder api)
    {
        var me = api.MapGroup("/me").WithTags(Tag);

        me.MapGet("/", async (HttpContext http, IQueryHandler<GetMeQuery, Result<MeResponse>> handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(new GetMeQuery(http.User.GetSubjectId()!.Value), cancellationToken)).ToHttpResult())
            .WithName("GetMe")
            .WithSummary("بيانات الحساب")
            .RequireCustomer(requireCompleteProfile: false)
            .Produces<MeResponse>()
            .ProducesCustomerProblems();

        me.MapPut("/", async (UpdateMeRequest request, HttpContext http, ICommandHandler<UpdateMeCommand, Result<MeResponse>> handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(new UpdateMeCommand(http.User.GetSubjectId()!.Value, request), cancellationToken)).ToHttpResult())
            .WithName("UpdateMe")
            .WithSummary("تعديل الاسم والبريد الإلكتروني")
            .RequireCustomer(requireCompleteProfile: false)
            .WithValidation<UpdateMeRequest>()
            .Produces<MeResponse>()
            .ProducesCustomerProblems();

        me.MapPut("/password", async (
                SetMyPasswordRequest request,
                HttpContext http,
                ICommandHandler<SetMyPasswordCommand, Result> handler,
                CancellationToken cancellationToken) =>
            {
                var command = new SetMyPasswordCommand(
                    http.User.GetSubjectId()!.Value, http.User.GetSessionId()!.Value, http.User.GetOtpSignInTime(), request);
                return (await handler.HandleAsync(command, cancellationToken)).ToHttpResult();
            })
            .WithName("SetMyPassword")
            .WithSummary("إنشاء أو تغيير كلمة المرور")
            .RequireCustomer(requireCompleteProfile: false)
            .WithValidation<SetMyPasswordRequest>()
            .Produces(StatusCodes.Status204NoContent)
            .ProducesCustomerProblems()
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        me.MapDelete("/", async (HttpContext http, ICommandHandler<DeleteMeCommand, Result> handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(new DeleteMeCommand(http.User.GetSubjectId()!.Value), cancellationToken))
                    .ToHttpResult(() => TypedResults.Accepted((string?)null)))
            .WithName("DeleteMe")
            .WithSummary("طلب حذف الحساب")
            .RequireCustomer(requireCompleteProfile: false)
            .Produces(StatusCodes.Status202Accepted)
            .ProducesCustomerProblems()
            .ProducesProblem(StatusCodes.Status409Conflict);

        return api;
    }

    internal static RouteHandlerBuilder ProducesCustomerProblems(this RouteHandlerBuilder builder) =>
        builder.ProducesProblem(StatusCodes.Status401Unauthorized).ProducesProblem(StatusCodes.Status403Forbidden);
}
