using Zebda.Api.Http;
using Zebda.Api.Http.Auth;
using Zebda.Application.Abstractions;
using Zebda.Application.Common.Paging;
using Zebda.Application.Identity.Contracts;
using Zebda.Application.Ordering;
using Zebda.Domain.Common;

namespace Zebda.Api.Endpoints.Ordering;

/// <summary>Admin orders (docs/06 §3.3, A05/A06): list, details, forward status, cancel and return.</summary>
public static class AdminOrderEndpoints
{
    public const string Tag = "AdminOrders";

    public static IEndpointRouteBuilder MapAdminOrderEndpoints(this IEndpointRouteBuilder api)
    {
        var orders = api.MapGroup("/admin/orders").WithTags(Tag);

        orders.MapGet("/", async ([AsParameters] AdminOrdersQueryParameters parameters, HttpContext http, IQueryHandler<AdminListOrdersQuery, PagedResponse<AdminOrderListItem>> handler, CancellationToken cancellationToken) =>
            {
                var query = parameters.ToQuery();
                return await http.ValidateAsync(query) ?? TypedResults.Ok(await handler.HandleAsync(query, cancellationToken));
            })
            .WithName("AdminListOrders")
            .WithSummary("قائمة الطلبات")
            .RequireAdmin(Permissions.OrdersRead)
            .Produces<PagedResponse<AdminOrderListItem>>()
            .ProducesValidationProblem()
            .ProducesAdminProblems();

        orders.MapGet("/{id:guid}", async (Guid id, IQueryHandler<AdminGetOrderQuery, Result<AdminOrderDetails>> handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(new AdminGetOrderQuery(id), cancellationToken)).ToHttpResult())
            .WithName("AdminGetOrder")
            .WithSummary("تفاصيل طلب")
            .RequireAdmin(Permissions.OrdersRead)
            .Produces<AdminOrderDetails>()
            .ProducesAdminNotFound();

        orders.MapPost("/{id:guid}/status", async (Guid id, AdminChangeOrderStatusRequest request, ICommandHandler<AdminChangeOrderStatusCommand, Result> handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(new AdminChangeOrderStatusCommand(id, request), cancellationToken)).ToHttpResult())
            .WithName("AdminChangeOrderStatus")
            .WithSummary("تغيير حالة الطلب للأمام")
            .RequireAdmin(Permissions.OrdersStatus)
            .WithValidation<AdminChangeOrderStatusRequest>()
            .Produces(StatusCodes.Status204NoContent)
            .ProducesValidationProblem()
            .ProducesAdminNotFound()
            .ProducesProblem(StatusCodes.Status409Conflict);

        orders.MapPost("/{id:guid}/cancel", async (Guid id, AdminOrderReasonRequest request, ICommandHandler<AdminCancelOrderCommand, Result> handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(new AdminCancelOrderCommand(id, request), cancellationToken)).ToHttpResult())
            .WithName("AdminCancelOrder")
            .WithSummary("إلغاء طلب")
            .RequireAdmin(Permissions.OrdersCancel)
            .WithValidation<AdminOrderReasonRequest>()
            .Produces(StatusCodes.Status204NoContent)
            .ProducesValidationProblem()
            .ProducesAdminNotFound()
            .ProducesProblem(StatusCodes.Status409Conflict);

        orders.MapPost("/{id:guid}/return", async (Guid id, AdminOrderReasonRequest request, ICommandHandler<AdminReturnOrderCommand, Result> handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(new AdminReturnOrderCommand(id, request), cancellationToken)).ToHttpResult())
            .WithName("AdminReturnOrder")
            .WithSummary("تسجيل مرتجع")
            .RequireAdmin(Permissions.OrdersCancel)
            .WithValidation<AdminOrderReasonRequest>()
            .Produces(StatusCodes.Status204NoContent)
            .ProducesValidationProblem()
            .ProducesAdminNotFound()
            .ProducesProblem(StatusCodes.Status409Conflict);

        return api;
    }
}
