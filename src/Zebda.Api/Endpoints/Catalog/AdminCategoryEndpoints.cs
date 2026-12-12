using Zebda.Api.Http;
using Zebda.Api.Http.Auth;
using Zebda.Application.Abstractions;
using Zebda.Application.Catalog.Admin;
using Zebda.Application.Common;
using Zebda.Application.Identity.Contracts;
using Zebda.Domain.Common;

namespace Zebda.Api.Endpoints.Catalog;

/// <summary>Admin categories (docs/06 §3.2, A04).</summary>
public static class AdminCategoryEndpoints
{
    public static IEndpointRouteBuilder MapAdminCategoryEndpoints(this IEndpointRouteBuilder api)
    {
        var categories = api.MapGroup("/admin/categories").WithTags(AdminCatalogEndpointExtensions.Tag);

        categories.MapGet("/", async (IQueryHandler<AdminListCategoriesQuery, IReadOnlyList<AdminCategoryResponse>> handler, CancellationToken cancellationToken) =>
                TypedResults.Ok(await handler.HandleAsync(new AdminListCategoriesQuery(), cancellationToken)))
            .WithName("AdminListCategories")
            .WithSummary("كل الأقسام بترتيب الشجرة")
            .RequireAdmin(Permissions.CatalogRead)
            .Produces<IReadOnlyList<AdminCategoryResponse>>()
            .ProducesAdminProblems();

        categories.MapGet("/{id:guid}", async (Guid id, HttpContext http, IQueryHandler<AdminGetCategoryQuery, Result<Versioned<AdminCategoryResponse>>> handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(new AdminGetCategoryQuery(id), cancellationToken)).ToVersionedResult(http))
            .WithName("AdminGetCategory")
            .WithETag()
            .WithSummary("بيانات قسم")
            .RequireAdmin(Permissions.CatalogRead)
            .Produces<AdminCategoryResponse>()
            .ProducesAdminNotFound();

        categories.MapPost("/", async (CategoryRequest request, HttpContext http, ICommandHandler<CategoryRequest, Result<Versioned<AdminCategoryResponse>>> handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(request, cancellationToken)).ToCreatedResult(http, c => $"/api/v1/admin/categories/{c.Id}"))
            .WithName("AdminCreateCategory")
            .WithETag()
            .WithSummary("إضافة قسم")
            .RequireAdmin(Permissions.CatalogWrite)
            .WithValidation<CategoryRequest>()
            .Produces<AdminCategoryResponse>(StatusCodes.Status201Created)
            .ProducesAdminProblems()
            .ProducesProblem(StatusCodes.Status409Conflict);

        categories.MapPut("/{id:guid}", async (Guid id, CategoryRequest request, HttpContext http, ICommandHandler<UpdateCategoryCommand, Result<Versioned<AdminCategoryResponse>>> handler, CancellationToken cancellationToken) =>
            {
                if (!http.Request.TryGetIfMatch(out var version, out var problem))
                {
                    return problem!;
                }

                return (await handler.HandleAsync(new UpdateCategoryCommand(id, version, request), cancellationToken)).ToVersionedResult(http);
            })
            .WithName("AdminUpdateCategory")
            .WithIfMatch()
            .WithSummary("تعديل قسم أو نقله")
            .RequireAdmin(Permissions.CatalogWrite)
            .WithValidation<CategoryRequest>()
            .Produces<AdminCategoryResponse>()
            .ProducesAdminNotFound()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesPreconditionProblems();

        categories.MapPost("/{id:guid}/activate", async (Guid id, ICommandHandler<SetCategoryActiveCommand, Result> handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(new SetCategoryActiveCommand(id, Active: true), cancellationToken)).ToHttpResult())
            .WithName("AdminActivateCategory")
            .WithSummary("تفعيل قسم")
            .RequireAdmin(Permissions.CatalogWrite)
            .Produces(StatusCodes.Status204NoContent)
            .ProducesAdminNotFound()
            .ProducesProblem(StatusCodes.Status412PreconditionFailed);

        categories.MapPost("/{id:guid}/deactivate", async (Guid id, ICommandHandler<SetCategoryActiveCommand, Result> handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(new SetCategoryActiveCommand(id, Active: false), cancellationToken)).ToHttpResult())
            .WithName("AdminDeactivateCategory")
            .WithSummary("إيقاف قسم")
            .RequireAdmin(Permissions.CatalogWrite)
            .Produces(StatusCodes.Status204NoContent)
            .ProducesAdminNotFound()
            .ProducesProblem(StatusCodes.Status412PreconditionFailed);

        categories.MapPut("/order", async (ReorderCategoriesRequest request, ICommandHandler<ReorderCategoriesRequest, Result> handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(request, cancellationToken)).ToHttpResult())
            .WithName("AdminReorderCategories")
            .WithSummary("ترتيب الأقسام داخل مستوى واحد")
            .RequireAdmin(Permissions.CatalogWrite)
            .WithValidation<ReorderCategoriesRequest>()
            .Produces(StatusCodes.Status204NoContent)
            .ProducesAdminProblems()
            .ProducesProblem(StatusCodes.Status412PreconditionFailed);

        return api;
    }
}
