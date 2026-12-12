using Zebda.Api.Http;
using Zebda.Application.Abstractions;
using Zebda.Application.Catalog.Browse;
using Zebda.Application.Common.Paging;
using Zebda.Domain.Common;

namespace Zebda.Api.Endpoints.Catalog;

/// <summary>Public catalogue (docs/06 §2.3): anonymous, only visible categories/products, no stock quantities.</summary>
public static class CatalogEndpoints
{
    public const string Tag = "Catalog";

    public static IEndpointRouteBuilder MapCatalogEndpoints(this IEndpointRouteBuilder api)
    {
        var catalog = api.MapGroup("/").WithTags(Tag).AllowAnonymous();

        catalog.MapGet("/categories", async (IQueryHandler<ListCategoriesQuery, IReadOnlyList<CategoryResponse>> handler, CancellationToken cancellationToken) =>
                TypedResults.Ok(await handler.HandleAsync(new ListCategoriesQuery(), cancellationToken)))
            .WithName("ListCategories")
            .WithSummary("الأقسام الظاهرة بترتيب الشجرة")
            .Produces<IReadOnlyList<CategoryResponse>>();

        catalog.MapGet("/home", async (IQueryHandler<GetHomeQuery, HomeResponse> handler, CancellationToken cancellationToken) =>
                TypedResults.Ok(await handler.HandleAsync(new GetHomeQuery(), cancellationToken)))
            .WithName("GetHome")
            .WithSummary("الصفحة الرئيسية: الأقسام والعروض والجديد")
            .Produces<HomeResponse>();

        catalog.MapGet("/products", async ([AsParameters] ProductsQueryParameters parameters, HttpContext http, IQueryHandler<ListProductsQuery, PagedResponse<ProductCard>> handler, CancellationToken cancellationToken) =>
            {
                var query = parameters.ToQuery();
                return await http.ValidateAsync(query) ?? TypedResults.Ok(await handler.HandleAsync(query, cancellationToken));
            })
            .WithName("ListProducts")
            .WithSummary("قائمة المنتجات مع البحث والتصفية والترتيب")
            .Produces<PagedResponse<ProductCard>>()
            .ProducesValidationProblem();

        catalog.MapGet("/products/{id:guid}", async (Guid id, IQueryHandler<GetProductQuery, Result<ProductDetails>> handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(new GetProductQuery(id), cancellationToken)).ToHttpResult())
            .WithName("GetProduct")
            .WithSummary("تفاصيل منتج")
            .Produces<ProductDetails>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        return api;
    }
}
