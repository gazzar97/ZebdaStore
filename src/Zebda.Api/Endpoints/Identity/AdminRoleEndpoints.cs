using Zebda.Api.Http;
using Zebda.Api.Http.Auth;
using Zebda.Application.Abstractions;
using Zebda.Application.Common;
using Zebda.Application.Identity.Admin;
using Zebda.Application.Identity.Contracts;
using Zebda.Domain.Common;

namespace Zebda.Api.Endpoints.Identity;

/// <summary>Admin roles and the permission catalogue (docs/06 §3.1, A14); all require <c>admins.manage</c>.</summary>
public static class AdminRoleEndpoints
{
    public const string Tag = "AdminRoles";

    public static IEndpointRouteBuilder MapAdminRoleEndpoints(this IEndpointRouteBuilder api)
    {
        var roles = api.MapGroup("/admin/roles").WithTags(Tag);

        roles.MapGet("/", async (IQueryHandler<ListRolesQuery, IReadOnlyList<RoleResponse>> handler, CancellationToken cancellationToken) =>
                TypedResults.Ok(await handler.HandleAsync(new ListRolesQuery(), cancellationToken)))
            .WithName("ListRoles")
            .WithSummary("قائمة الأدوار")
            .RequireAdmin(Permissions.AdminsManage)
            .ProducesAdminProblems();

        roles.MapGet("/{id:guid}", async (Guid id, HttpContext http, IQueryHandler<GetRoleQuery, Result<Versioned<RoleResponse>>> handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(new GetRoleQuery(id), cancellationToken)).ToVersionedResult(http))
            .WithName("GetRole")
            .WithETag()
            .WithSummary("بيانات دور")
            .RequireAdmin(Permissions.AdminsManage)
            .Produces<RoleResponse>()
            .ProducesAdminProblems()
            .ProducesProblem(StatusCodes.Status404NotFound);

        roles.MapPost("/", async (RoleRequest request, HttpContext http, ICommandHandler<RoleRequest, Result<Versioned<RoleResponse>>> handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(request, cancellationToken)).ToHttpResult(created =>
                {
                    http.Response.SetETag(created.Version);
                    return TypedResults.Created($"/api/v1/admin/roles/{created.Value.Id}", created.Value);
                }))
            .WithName("CreateRole")
            .WithETag()
            .WithSummary("إضافة دور")
            .RequireAdmin(Permissions.AdminsManage)
            .WithValidation<RoleRequest>()
            .Produces<RoleResponse>(StatusCodes.Status201Created)
            .ProducesAdminProblems()
            .ProducesProblem(StatusCodes.Status409Conflict);

        roles.MapPut("/{id:guid}", async (Guid id, RoleRequest request, HttpContext http, ICommandHandler<UpdateRoleCommand, Result<Versioned<RoleResponse>>> handler, CancellationToken cancellationToken) =>
            {
                if (!http.Request.TryGetIfMatch(out var version, out var problem))
                {
                    return problem!;
                }

                return (await handler.HandleAsync(new UpdateRoleCommand(id, version, request), cancellationToken)).ToVersionedResult(http);
            })
            .WithName("UpdateRole")
            .WithIfMatch()
            .WithSummary("تعديل دور")
            .RequireAdmin(Permissions.AdminsManage)
            .WithValidation<RoleRequest>()
            .Produces<RoleResponse>()
            .ProducesAdminProblems()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status412PreconditionFailed)
            .ProducesProblem(StatusCodes.Status428PreconditionRequired);

        roles.MapDelete("/{id:guid}", async (Guid id, ICommandHandler<DeleteRoleCommand, Result> handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(new DeleteRoleCommand(id), cancellationToken)).ToHttpResult())
            .WithName("DeleteRole")
            .WithSummary("حذف دور")
            .RequireAdmin(Permissions.AdminsManage)
            .Produces(StatusCodes.Status204NoContent)
            .ProducesAdminProblems()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        api.MapGet("/admin/permissions", async (IQueryHandler<ListPermissionsQuery, IReadOnlyList<PermissionResponse>> handler, CancellationToken cancellationToken) =>
                TypedResults.Ok(await handler.HandleAsync(new ListPermissionsQuery(), cancellationToken)))
            .WithTags(Tag)
            .WithName("ListPermissions")
            .WithSummary("قائمة الصلاحيات")
            .RequireAdmin(Permissions.AdminsManage)
            .ProducesAdminProblems();

        return api;
    }
}
