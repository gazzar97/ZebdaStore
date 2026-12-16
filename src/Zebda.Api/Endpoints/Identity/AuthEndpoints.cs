using Zebda.Api.Http;
using Zebda.Api.Http.Auth;
using Zebda.Api.Http.RateLimiting;
using Zebda.Application.Abstractions;
using Zebda.Application.Identity.Auth;
using Zebda.Domain.Common;

namespace Zebda.Api.Endpoints.Identity;

/// <summary>Customer phone-OTP authentication (docs/06 §2.1).</summary>
public static class AuthEndpoints
{
    public const string Tag = "Auth";

    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder api)
    {
        var auth = api.MapGroup("/auth").WithTags(Tag);

        auth.MapPost("/otp/request", async (
                RequestOtpRequest request,
                HttpContext http,
                ICommandHandler<RequestOtpCommand, Result<RequestOtpResponse>> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.HandleAsync(new RequestOtpCommand(request.Phone, ClientIp(http)), cancellationToken);
                return result.ToHttpResult();
            })
            .WithName("RequestOtp")
            .WithSummary("طلب رمز تحقق برسالة نصية")
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.OtpRequest)
            .WithValidation<RequestOtpRequest>()
            .Produces<RequestOtpResponse>()
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        auth.MapPost("/otp/verify", async (
                VerifyOtpRequest request,
                ICommandHandler<VerifyOtpRequest, Result<CustomerAuthResponse>> handler,
                CancellationToken cancellationToken) =>
                (await handler.HandleAsync(request, cancellationToken)).ToHttpResult())
            .WithName("VerifyOtp")
            .WithSummary("التحقق من الرمز وتسجيل الدخول")
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.OtpVerify)
            .WithValidation<VerifyOtpRequest>()
            .Produces<CustomerAuthResponse>()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        auth.MapPost("/login/options", async (
                LoginOptionsRequest request,
                IQueryHandler<LoginOptionsRequest, Result<LoginOptionsResponse>> handler,
                CancellationToken cancellationToken) =>
                (await handler.HandleAsync(request, cancellationToken)).ToHttpResult())
            .WithName("GetLoginOptions")
            .WithSummary("طرق تسجيل الدخول المتاحة لرقم الموبايل")
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.LoginOptions)
            .WithValidation<LoginOptionsRequest>()
            .Produces<LoginOptionsResponse>()
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        auth.MapPost("/password/login", async (
                PasswordLoginRequest request,
                ICommandHandler<PasswordLoginRequest, Result<CustomerAuthResponse>> handler,
                CancellationToken cancellationToken) =>
                (await handler.HandleAsync(request, cancellationToken)).ToHttpResult())
            .WithName("PasswordLogin")
            .WithSummary("تسجيل الدخول بكلمة المرور")
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.PasswordLogin)
            .WithValidation<PasswordLoginRequest>()
            .Produces<CustomerAuthResponse>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        auth.MapPost("/token/refresh", async (
                RefreshTokenRequest request,
                ICommandHandler<RefreshTokenRequest, Result<CustomerAuthResponse>> handler,
                CancellationToken cancellationToken) =>
                (await handler.HandleAsync(request, cancellationToken)).ToHttpResult())
            .WithName("RefreshToken")
            .WithSummary("تجديد رموز الدخول")
            .AllowAnonymous()
            .WithValidation<RefreshTokenRequest>()
            .Produces<CustomerAuthResponse>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        auth.MapPost("/logout", async (
                HttpContext http,
                ICommandHandler<LogoutCommand, Result> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.HandleAsync(new LogoutCommand(http.User.GetSubjectId()!.Value, http.User.GetSessionId()!.Value), cancellationToken);
                return result.ToHttpResult();
            })
            .WithName("Logout")
            .WithSummary("تسجيل الخروج من هذا الجهاز")
            .RequireCustomer(requireCompleteProfile: false)
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        return api;
    }

    internal static string? ClientIp(HttpContext http)
    {
        var address = http.Connection.RemoteIpAddress;
        if (address is null)
        {
            return null;
        }

        return (address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address).ToString();
    }

}
