using Zebda.Api.Http;
using Zebda.Api.Http.Auth;
using Zebda.Api.Http.RateLimiting;
using Zebda.Application.Abstractions;
using Zebda.Application.Identity.Admin;
using Zebda.Domain.Common;

namespace Zebda.Api.Endpoints.Identity;

/// <summary>Admin login, refresh, logout, own profile and password (docs/06 §3.1).</summary>
public static class AdminAuthEndpoints
{
    public const string Tag = "AdminAuth";

    public static IEndpointRouteBuilder MapAdminAuthEndpoints(this IEndpointRouteBuilder api)
    {
        var auth = api.MapGroup("/admin/auth").WithTags(Tag);

        auth.MapPost("/login", async (AdminLoginRequest request, ICommandHandler<AdminLoginRequest, Result<AdminAuthResponse>> handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(request, cancellationToken)).ToHttpResult())
            .WithName("AdminLogin")
            .WithSummary("تسجيل دخول المسؤول")
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.AdminLogin)
            .WithValidation<AdminLoginRequest>()
            .Produces<AdminAuthResponse>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        auth.MapPost("/refresh", async (AdminRefreshRequest request, ICommandHandler<AdminRefreshRequest, Result<AdminAuthResponse>> handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(request, cancellationToken)).ToHttpResult())
            .WithName("AdminRefresh")
            .WithSummary("تجديد جلسة المسؤول")
            .AllowAnonymous()
            .WithValidation<AdminRefreshRequest>()
            .Produces<AdminAuthResponse>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        auth.MapPost("/logout", async (HttpContext http, ICommandHandler<AdminLogoutCommand, Result> handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(new AdminLogoutCommand(http.User.GetSubjectId()!.Value, http.User.GetSessionId()!.Value), cancellationToken)).ToHttpResult())
            .WithName("AdminLogout")
            .WithSummary("تسجيل خروج المسؤول")
            .RequireAdmin(allowPendingPasswordChange: true)
            .Produces(StatusCodes.Status204NoContent)
            .ProducesAdminProblems();

        var me = api.MapGroup("/admin/me").WithTags(Tag);

        me.MapGet("/", async (HttpContext http, IQueryHandler<GetAdminMeQuery, Result<AdminProfile>> handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(new GetAdminMeQuery(http.User.GetSubjectId()!.Value), cancellationToken)).ToHttpResult())
            .WithName("GetAdminMe")
            .WithSummary("بيانات المسؤول الحالي وصلاحياته")
            .RequireAdmin(allowPendingPasswordChange: true)
            .Produces<AdminProfile>()
            .ProducesAdminProblems();

        me.MapPut("/password", async (ChangePasswordRequest request, HttpContext http, ICommandHandler<ChangeAdminPasswordCommand, Result> handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(new ChangeAdminPasswordCommand(http.User.GetSubjectId()!.Value, http.User.GetSessionId()!.Value, request), cancellationToken)).ToHttpResult())
            .WithName("ChangeAdminPassword")
            .WithSummary("تغيير كلمة المرور")
            .RequireAdmin(allowPendingPasswordChange: true)
            .WithValidation<ChangePasswordRequest>()
            .Produces(StatusCodes.Status204NoContent)
            .ProducesAdminProblems()
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        return api;
    }

    internal static RouteHandlerBuilder ProducesAdminProblems(this RouteHandlerBuilder builder) =>
        builder.ProducesProblem(StatusCodes.Status401Unauthorized).ProducesProblem(StatusCodes.Status403Forbidden);
}
