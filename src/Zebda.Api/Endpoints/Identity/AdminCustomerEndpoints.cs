using Microsoft.AspNetCore.Mvc;
using Zebda.Api.Http;
using Zebda.Api.Http.Auth;
using Zebda.Application.Abstractions;
using Zebda.Application.Common.Paging;
using Zebda.Application.Identity.AdminCustomers;
using Zebda.Application.Identity.Contracts;
using Zebda.Domain.Common;

namespace Zebda.Api.Endpoints.Identity;

/// <summary>
/// Customers admin (docs/06 §3.4, A07): list, details, block and unblock. <c>GET …/{id}/orders</c> of the same tag is
/// mapped by the Ordering module (<c>AdminCustomerOrderEndpoints</c>).
/// </summary>
public static class AdminCustomerEndpoints
{
    public const string Tag = "AdminCustomers";

    public static IEndpointRouteBuilder MapAdminCustomerEndpoints(this IEndpointRouteBuilder api)
    {
        var customers = api.MapGroup("/admin/customers").WithTags(Tag);

        customers.MapGet("/", async ([AsParameters] AdminCustomersQueryParameters parameters, HttpContext http, IQueryHandler<AdminListCustomersQuery, PagedResponse<AdminCustomerListItem>> handler, CancellationToken cancellationToken) =>
            {
                var query = parameters.ToQuery();
                return await http.ValidateAsync(query) ?? TypedResults.Ok(await handler.HandleAsync(query, cancellationToken));
            })
            .WithName("AdminListCustomers")
            .WithSummary("قائمة العملاء")
            .RequireAdmin(Permissions.CustomersRead)
            .Produces<PagedResponse<AdminCustomerListItem>>()
            .ProducesValidationProblem()
            .ProducesAdminProblems();

        customers.MapGet("/{id:guid}", async (Guid id, IQueryHandler<AdminGetCustomerQuery, Result<AdminCustomerDetails>> handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(new AdminGetCustomerQuery(id), cancellationToken)).ToHttpResult())
            .WithName("AdminGetCustomer")
            .WithSummary("تفاصيل عميل")
            .RequireAdmin(Permissions.CustomersRead)
            .Produces<AdminCustomerDetails>()
            .ProducesAdminNotFound();

        customers.MapPost("/{id:guid}/block", async (Guid id, AdminBlockCustomerRequest request, ICommandHandler<AdminBlockCustomerCommand, Result> handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(new AdminBlockCustomerCommand(id, request), cancellationToken)).ToHttpResult())
            .WithName("AdminBlockCustomer")
            .WithSummary("إيقاف حساب عميل")
            .RequireAdmin(Permissions.CustomersManage)
            .WithValidation<AdminBlockCustomerRequest>()
            .Produces(StatusCodes.Status204NoContent)
            .ProducesValidationProblem()
            .ProducesAdminNotFound()
            .ProducesProblem(StatusCodes.Status409Conflict);

        customers.MapPost("/{id:guid}/unblock", async (Guid id, ICommandHandler<AdminUnblockCustomerCommand, Result> handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(new AdminUnblockCustomerCommand(id), cancellationToken)).ToHttpResult())
            .WithName("AdminUnblockCustomer")
            .WithSummary("إعادة تفعيل حساب عميل")
            .RequireAdmin(Permissions.CustomersManage)
            .Produces(StatusCodes.Status204NoContent)
            .ProducesAdminNotFound()
            .ProducesProblem(StatusCodes.Status409Conflict);

        return api;
    }
}

/// <summary>Query string of <c>GET /admin/customers</c> (docs/06 §3.4).</summary>
public sealed class AdminCustomersQueryParameters
{
    [FromQuery(Name = "q")]
    public string? Q { get; init; }

    /// <summary>A <c>CustomerStatus</c> name (case-insensitive); documented as the <c>CustomerStatus</c> enum.</summary>
    [FromQuery(Name = "status")]
    public string? Status { get; init; }

    [FromQuery(Name = "page")]
    public int? Page { get; init; }

    [FromQuery(Name = "pageSize")]
    public int? PageSize { get; init; }

    public AdminListCustomersQuery ToQuery() => new(Q, Status, Page ?? 1, PageSize ?? Paging.DefaultPageSize);
}
