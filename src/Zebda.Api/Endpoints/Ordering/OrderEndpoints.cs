using Zebda.Api.Http;
using Zebda.Api.Http.Auth;
using Zebda.Api.Http.Idempotency;
using Zebda.Api.Http.RateLimiting;
using Zebda.Application.Abstractions;
using Zebda.Application.Common.Paging;
using Zebda.Application.Ordering;
using Zebda.Domain.Common;

namespace Zebda.Api.Endpoints.Ordering;

/// <summary>Checkout and the customer's orders (docs/06 §2.5); customer token with a complete profile.</summary>
public static class OrderEndpoints
{
    public const string Tag = "Orders";

    public static IEndpointRouteBuilder MapOrderEndpoints(this IEndpointRouteBuilder api)
    {
        var orders = api.MapGroup("/orders").WithTags(Tag);

        orders.MapPost("/", async (
                PlaceOrderRequest request,
                HttpContext http,
                ICommandHandler<PlaceOrderCommand, Result<PlaceOrderResponse>> handler,
                CancellationToken cancellationToken) =>
            {
                var key = http.Items[IdempotencyFilter.ItemKey] as string
                    ?? throw new InvalidOperationException("The idempotency filter runs before the handler.");
                var result = await handler.HandleAsync(new PlaceOrderCommand(http.User.GetSubjectId()!.Value, key, request), cancellationToken);
                return result.ToHttpResult(placed => TypedResults.Created($"/api/v1/orders/{placed.OrderId}", placed));
            })
            .WithName("PlaceOrder")
            .WithSummary("تأكيد الطلب من السلة (الدفع عند الاستلام)")
            .RequireCustomer()
            .RequireRateLimiting(RateLimitPolicies.Checkout)
            .RequireIdempotencyKey()
            .WithValidation<PlaceOrderRequest>()
            .Produces<PlaceOrderResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesOrderProblems()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        orders.MapGet("/", async ([AsParameters] OrdersQueryParameters parameters, HttpContext http, IQueryHandler<ListOrdersQuery, PagedResponse<OrderSummary>> handler, CancellationToken cancellationToken) =>
            {
                var query = parameters.ToQuery(http.User.GetSubjectId()!.Value);
                return await http.ValidateAsync(query) ?? TypedResults.Ok(await handler.HandleAsync(query, cancellationToken));
            })
            .WithName("ListOrders")
            .WithSummary("طلباتي")
            .RequireCustomer()
            .Produces<PagedResponse<OrderSummary>>()
            .ProducesValidationProblem()
            .ProducesOrderProblems();

        orders.MapGet("/{id:guid}", async (Guid id, HttpContext http, IQueryHandler<GetOrderQuery, Result<OrderDetails>> handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(new GetOrderQuery(http.User.GetSubjectId()!.Value, id), cancellationToken)).ToHttpResult())
            .WithName("GetOrder")
            .WithSummary("تفاصيل طلب")
            .RequireCustomer()
            .Produces<OrderDetails>()
            .ProducesOrderProblems()
            .ProducesProblem(StatusCodes.Status404NotFound);

        orders.MapPost("/{id:guid}/cancel", async (Guid id, CancelOrderRequest request, HttpContext http, ICommandHandler<CancelOrderCommand, Result> handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(new CancelOrderCommand(http.User.GetSubjectId()!.Value, id, request), cancellationToken)).ToHttpResult())
            .WithName("CancelOrder")
            .WithSummary("إلغاء طلب")
            .RequireCustomer()
            .WithValidation<CancelOrderRequest>()
            .Produces(StatusCodes.Status204NoContent)
            .ProducesValidationProblem()
            .ProducesOrderProblems()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        return api;
    }

    /// <summary>401, 403 (incomplete profile, blocked) and 429.</summary>
    private static RouteHandlerBuilder ProducesOrderProblems(this RouteHandlerBuilder builder) =>
        builder.ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);
}
