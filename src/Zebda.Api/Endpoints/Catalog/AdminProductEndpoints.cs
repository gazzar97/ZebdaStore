using Zebda.Api.Http;
using Zebda.Api.Http.Auth;
using Zebda.Application.Abstractions;
using Zebda.Application.Catalog.Admin;
using Zebda.Application.Common;
using Zebda.Application.Common.Paging;
using Zebda.Application.Identity.Contracts;
using Zebda.Domain.Common;

namespace Zebda.Api.Endpoints.Catalog;

/// <summary>Admin products (docs/06 §3.2, A02/A03).</summary>
public static class AdminProductEndpoints
{
    public static IEndpointRouteBuilder MapAdminProductEndpoints(this IEndpointRouteBuilder api)
    {
        var products = api.MapGroup("/admin/products").WithTags(AdminCatalogEndpointExtensions.Tag);

        products.MapGet("/", async ([AsParameters] AdminProductsQueryParameters parameters, HttpContext http, IQueryHandler<AdminListProductsQuery, PagedResponse<AdminProductListItem>> handler, CancellationToken cancellationToken) =>
            {
                var query = parameters.ToQuery();
                return await http.ValidateAsync(query) ?? TypedResults.Ok(await handler.HandleAsync(query, cancellationToken));
            })
            .WithName("AdminListProducts")
            .WithSummary("قائمة المنتجات للإدارة")
            .RequireAdmin(Permissions.CatalogRead)
            .Produces<PagedResponse<AdminProductListItem>>()
            .ProducesValidationProblem()
            .ProducesAdminProblems();

        products.MapGet("/{id:guid}", async (Guid id, HttpContext http, IQueryHandler<AdminGetProductQuery, Result<Versioned<AdminProductResponse>>> handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(new AdminGetProductQuery(id), cancellationToken)).ToVersionedResult(http))
            .WithName("AdminGetProduct")
            .WithETag()
            .WithSummary("بيانات منتج مع العبوات والصور")
            .RequireAdmin(Permissions.CatalogRead)
            .Produces<AdminProductResponse>()
            .ProducesAdminNotFound();

        products.MapPost("/", async (ProductRequest request, HttpContext http, ICommandHandler<ProductRequest, Result<Versioned<AdminProductResponse>>> handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(request, cancellationToken)).ToCreatedResult(http, p => $"/api/v1/admin/products/{p.Id}"))
            .WithName("AdminCreateProduct")
            .WithETag()
            .WithSummary("إضافة منتج (غير مفعّل)")
            .RequireAdmin(Permissions.CatalogWrite)
            .WithValidation<ProductRequest>()
            .Produces<AdminProductResponse>(StatusCodes.Status201Created)
            .ProducesAdminProblems();

        products.MapPut("/{id:guid}", async (Guid id, ProductRequest request, HttpContext http, ICommandHandler<UpdateProductCommand, Result<Versioned<AdminProductResponse>>> handler, CancellationToken cancellationToken) =>
            {
                if (!http.Request.TryGetIfMatch(out var version, out var problem))
                {
                    return problem!;
                }

                return (await handler.HandleAsync(new UpdateProductCommand(id, version, request), cancellationToken)).ToVersionedResult(http);
            })
            .WithName("AdminUpdateProduct")
            .WithIfMatch()
            .WithSummary("تعديل منتج")
            .RequireAdmin(Permissions.CatalogWrite)
            .WithValidation<ProductRequest>()
            .Produces<AdminProductResponse>()
            .ProducesAdminNotFound()
            .ProducesPreconditionProblems();

        products.MapPost("/{id:guid}/activate", async (Guid id, ICommandHandler<SetProductActiveCommand, Result> handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(new SetProductActiveCommand(id, Active: true), cancellationToken)).ToHttpResult())
            .WithName("AdminActivateProduct")
            .WithSummary("تفعيل منتج")
            .RequireAdmin(Permissions.CatalogWrite)
            .Produces(StatusCodes.Status204NoContent)
            .ProducesAdminNotFound()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status412PreconditionFailed);

        products.MapPost("/{id:guid}/deactivate", async (Guid id, ICommandHandler<SetProductActiveCommand, Result> handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(new SetProductActiveCommand(id, Active: false), cancellationToken)).ToHttpResult())
            .WithName("AdminDeactivateProduct")
            .WithSummary("إيقاف منتج")
            .RequireAdmin(Permissions.CatalogWrite)
            .Produces(StatusCodes.Status204NoContent)
            .ProducesAdminNotFound()
            .ProducesProblem(StatusCodes.Status412PreconditionFailed);

        products.MapPut("/{id:guid}/images", async (Guid id, SetProductImagesRequest request, ICommandHandler<SetProductImagesCommand, Result> handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(new SetProductImagesCommand(id, request), cancellationToken)).ToHttpResult())
            .WithName("AdminSetProductImages")
            .WithSummary("تحديد صور المنتج وترتيبها")
            .RequireAdmin(Permissions.CatalogWrite)
            .WithValidation<SetProductImagesRequest>()
            .Produces(StatusCodes.Status204NoContent)
            .ProducesAdminNotFound()
            .ProducesProblem(StatusCodes.Status412PreconditionFailed);

        products.MapPost("/{id:guid}/variants", async (Guid id, CreateVariantRequest request, HttpContext http, ICommandHandler<CreateVariantCommand, Result<Versioned<AdminVariantResponse>>> handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(new CreateVariantCommand(id, request), cancellationToken)).ToCreatedResult(http, v => $"/api/v1/admin/variants/{v.Id}"))
            .WithName("AdminCreateVariant")
            .WithETag()
            .WithSummary("إضافة عبوة لمنتج")
            .RequireAdmin(Permissions.CatalogWrite, Permissions.CatalogPricing)
            .WithValidation<CreateVariantRequest>()
            .Produces<AdminVariantResponse>(StatusCodes.Status201Created)
            .ProducesAdminNotFound()
            .ProducesProblem(StatusCodes.Status409Conflict);

        return api;
    }
}
