using Zebda.Api.Http;
using Zebda.Api.Http.Auth;
using Zebda.Application.Abstractions;
using Zebda.Application.Common;
using Zebda.Application.Common.Paging;
using Zebda.Application.Identity.Admin;
using Zebda.Application.Identity.Contracts;
using Zebda.Domain.Common;

namespace Zebda.Api.Endpoints.Identity;

/// <summary>Admin users (docs/06 §3.1, A14); all require <c>admins.manage</c>.</summary>
public static class AdminUserEndpoints
{
    public const string Tag = "AdminUsers";

    public static IEndpointRouteBuilder MapAdminUserEndpoints(this IEndpointRouteBuilder api)
    {
        var users = api.MapGroup("/admin/admin-users").WithTags(Tag);

        users.MapGet("/", async ([AsParameters] AdminUsersQueryParameters parameters, HttpContext http, IQueryHandler<ListAdminUsersQuery, PagedResponse<AdminUserResponse>> handler, CancellationToken cancellationToken) =>
            {
                var query = parameters.ToQuery();
                return await http.ValidateAsync(query) ?? TypedResults.Ok(await handler.HandleAsync(query, cancellationToken));
            })
            .WithName("ListAdminUsers")
            .WithSummary("قائمة المستخدمين")
            .RequireAdmin(Permissions.AdminsManage)
            .Produces<PagedResponse<AdminUserResponse>>()
            .ProducesValidationProblem()
            .ProducesAdminProblems();

        users.MapGet("/{id:guid}", async (Guid id, HttpContext http, IQueryHandler<GetAdminUserQuery, Result<Versioned<AdminUserResponse>>> handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(new GetAdminUserQuery(id), cancellationToken)).ToVersionedResult(http))
            .WithName("GetAdminUser")
            .WithETag()
            .WithSummary("بيانات مستخدم")
            .RequireAdmin(Permissions.AdminsManage)
            .Produces<AdminUserResponse>()
            .ProducesAdminProblems()
            .ProducesProblem(StatusCodes.Status404NotFound);

        users.MapPost("/", async (CreateAdminUserRequest request, HttpContext http, ICommandHandler<CreateAdminUserRequest, Result<Versioned<CreateAdminUserResponse>>> handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(request, cancellationToken)).ToHttpResult(created =>
                {
                    http.Response.SetETag(created.Version);
                    return TypedResults.Created($"/api/v1/admin/admin-users/{created.Value.AdminUser.Id}", created.Value);
                }))
            .WithName("CreateAdminUser")
            .WithETag()
            .WithSummary("إضافة مستخدم بكلمة مرور مؤقتة")
            .RequireAdmin(Permissions.AdminsManage)
            .WithValidation<CreateAdminUserRequest>()
            .Produces<CreateAdminUserResponse>(StatusCodes.Status201Created)
            .ProducesAdminProblems()
            .ProducesProblem(StatusCodes.Status409Conflict);

        users.MapPut("/{id:guid}", async (Guid id, UpdateAdminUserRequest request, HttpContext http, ICommandHandler<UpdateAdminUserCommand, Result<Versioned<AdminUserResponse>>> handler, CancellationToken cancellationToken) =>
            {
                if (!http.Request.TryGetIfMatch(out var version, out var problem))
                {
                    return problem!;
                }

                return (await handler.HandleAsync(new UpdateAdminUserCommand(id, version, request), cancellationToken)).ToVersionedResult(http);
            })
            .WithName("UpdateAdminUser")
            .WithIfMatch()
            .WithSummary("تعديل مستخدم")
            .RequireAdmin(Permissions.AdminsManage)
            .WithValidation<UpdateAdminUserRequest>()
            .Produces<AdminUserResponse>()
            .ProducesAdminProblems()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status412PreconditionFailed)
            .ProducesProblem(StatusCodes.Status428PreconditionRequired);

        users.MapDelete("/{id:guid}", async (Guid id, ICommandHandler<DeactivateAdminUserCommand, Result> handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(new DeactivateAdminUserCommand(id), cancellationToken)).ToHttpResult())
            .WithName("DeactivateAdminUser")
            .WithSummary("إيقاف مستخدم")
            .RequireAdmin(Permissions.AdminsManage)
            .Produces(StatusCodes.Status204NoContent)
            .ProducesAdminProblems()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        users.MapPost("/{id:guid}/reset-password", async (Guid id, ICommandHandler<ResetAdminUserPasswordCommand, Result<TemporaryPasswordResponse>> handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(new ResetAdminUserPasswordCommand(id), cancellationToken)).ToHttpResult())
            .WithName("ResetAdminUserPassword")
            .WithSummary("إعادة تعيين كلمة المرور")
            .RequireAdmin(Permissions.AdminsManage)
            .Produces<TemporaryPasswordResponse>()
            .ProducesAdminProblems()
            .ProducesProblem(StatusCodes.Status404NotFound);

        return api;
    }

    /// <summary>200 with the value and its <c>ETag</c>.</summary>
    internal static IResult ToVersionedResult<T>(this Result<Versioned<T>> result, HttpContext http) =>
        result.ToHttpResult(versioned =>
        {
            http.Response.SetETag(versioned.Version);
            return TypedResults.Ok(versioned.Value);
        });
}
