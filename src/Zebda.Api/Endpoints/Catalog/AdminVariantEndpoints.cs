using Zebda.Api.Http;
using Zebda.Api.Http.Auth;
using Zebda.Api.Http.Idempotency;
using Zebda.Application.Abstractions;
using Zebda.Application.Catalog.Admin;
using Zebda.Application.Common;
using Zebda.Application.Common.Paging;
using Zebda.Application.Identity.Contracts;
using Zebda.Domain.Common;

namespace Zebda.Api.Endpoints.Catalog;

/// <summary>Admin variants, prices and stock (docs/06 §3.2, A03); the variant <c>ETag</c> is its admin <c>version</c> (D-041).</summary>
public static class AdminVariantEndpoints
{
    public static IEndpointRouteBuilder MapAdminVariantEndpoints(this IEndpointRouteBuilder api)
    {
        var variants = api.MapGroup("/admin/variants").WithTags(AdminCatalogEndpointExtensions.Tag);

        variants.MapGet("/{id:guid}", async (Guid id, HttpContext http, IQueryHandler<AdminGetVariantQuery, Result<Versioned<AdminVariantResponse>>> handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(new AdminGetVariantQuery(id), cancellationToken)).ToVersionedResult(http))
            .WithName("AdminGetVariant")
            .WithETag()
            .WithSummary("بيانات عبوة")
            .RequireAdmin(Permissions.CatalogRead)
            .Produces<AdminVariantResponse>()
            .ProducesAdminNotFound();

        variants.MapPut("/{id:guid}", async (Guid id, UpdateVariantRequest request, HttpContext http, ICommandHandler<UpdateVariantCommand, Result<Versioned<AdminVariantResponse>>> handler, CancellationToken cancellationToken) =>
            {
                if (!http.Request.TryGetIfMatch(out var version, out var problem))
                {
                    return problem!;
                }

                return (await handler.HandleAsync(new UpdateVariantCommand(id, unchecked((int)version), request), cancellationToken)).ToVersionedResult(http);
            })
            .WithName("AdminUpdateVariant")
            .WithIfMatch()
            .WithSummary("تعديل عبوة")
            .RequireAdmin(Permissions.CatalogWrite)
            .WithValidation<UpdateVariantRequest>()
            .Produces<AdminVariantResponse>()
            .ProducesAdminNotFound()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesPreconditionProblems();

        variants.MapPost("/{id:guid}/activate", async (Guid id, ICommandHandler<SetVariantActiveCommand, Result> handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(new SetVariantActiveCommand(id, Active: true), cancellationToken)).ToHttpResult())
            .WithName("AdminActivateVariant")
            .WithSummary("تفعيل عبوة")
            .RequireAdmin(Permissions.CatalogWrite)
            .Produces(StatusCodes.Status204NoContent)
            .ProducesAdminNotFound()
            .ProducesProblem(StatusCodes.Status412PreconditionFailed);

        variants.MapPost("/{id:guid}/deactivate", async (Guid id, ICommandHandler<SetVariantActiveCommand, Result> handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(new SetVariantActiveCommand(id, Active: false), cancellationToken)).ToHttpResult())
            .WithName("AdminDeactivateVariant")
            .WithSummary("إيقاف عبوة")
            .RequireAdmin(Permissions.CatalogWrite)
            .Produces(StatusCodes.Status204NoContent)
            .ProducesAdminNotFound()
            .ProducesProblem(StatusCodes.Status412PreconditionFailed);

        variants.MapPut("/{id:guid}/price", async (Guid id, SetVariantPriceRequest request, HttpContext http, ICommandHandler<SetVariantPriceCommand, Result<Versioned<AdminVariantResponse>>> handler, CancellationToken cancellationToken) =>
            {
                if (!http.Request.TryGetIfMatch(out var version, out var problem))
                {
                    return problem!;
                }

                return (await handler.HandleAsync(new SetVariantPriceCommand(id, unchecked((int)version), request), cancellationToken)).ToVersionedResult(http);
            })
            .WithName("AdminSetVariantPrice")
            .WithIfMatch()
            .WithSummary("تعديل السعر وسعر العرض")
            .RequireAdmin(Permissions.CatalogPricing)
            .WithValidation<SetVariantPriceRequest>()
            .Produces<AdminVariantResponse>()
            .ProducesAdminNotFound()
            .ProducesPreconditionProblems();

        variants.MapPost("/{id:guid}/stock-adjustments", async (Guid id, StockAdjustmentRequest request, HttpContext http, ICommandHandler<AdjustStockCommand, Result<StockAdjustmentResponse>> handler, CancellationToken cancellationToken) =>
            {
                var key = http.Items[IdempotencyFilter.ItemKey] as string
                    ?? throw new InvalidOperationException("The idempotency filter runs before the handler.");
                return (await handler.HandleAsync(new AdjustStockCommand(id, Guid.Parse(key), request), cancellationToken)).ToHttpResult();
            })
            .WithName("AdminAdjustStock")
            .WithSummary("تعديل المخزون")
            .RequireAdmin(Permissions.CatalogStock)
            .RequireIdempotencyKey()
            .WithValidation<StockAdjustmentRequest>()
            .Produces<StockAdjustmentResponse>()
            .ProducesAdminNotFound()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        variants.MapGet("/{id:guid}/stock-movements", async (Guid id, [AsParameters] PageQueryParameters parameters, HttpContext http, IQueryHandler<ListStockMovementsQuery, Result<PagedResponse<StockMovementResponse>>> handler, CancellationToken cancellationToken) =>
            {
                var query = new ListStockMovementsQuery(id, parameters.Page ?? 1, parameters.PageSize ?? Paging.DefaultPageSize);
                return await http.ValidateAsync(query) ?? (await handler.HandleAsync(query, cancellationToken)).ToHttpResult();
            })
            .WithName("AdminListStockMovements")
            .WithSummary("حركات المخزون لعبوة")
            .RequireAdmin(Permissions.CatalogRead)
            .Produces<PagedResponse<StockMovementResponse>>()
            .ProducesValidationProblem()
            .ProducesAdminNotFound();

        return api;
    }
}
