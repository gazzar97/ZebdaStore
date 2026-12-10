using Zebda.Api.Http;
using Zebda.Api.Http.Auth;
using Zebda.Application.Abstractions;
using Zebda.Application.Identity.Profile;
using Zebda.Domain.Common;

namespace Zebda.Api.Endpoints.Identity;

/// <summary>Customer addresses (docs/06 §2.2); require a complete profile.</summary>
public static class AddressEndpoints
{
    public static IEndpointRouteBuilder MapAddressEndpoints(this IEndpointRouteBuilder api)
    {
        var addresses = api.MapGroup("/me/addresses").WithTags(ProfileEndpoints.Tag);

        addresses.MapGet("/", async (HttpContext http, IQueryHandler<ListAddressesQuery, Result<IReadOnlyList<AddressResponse>>> handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(new ListAddressesQuery(http.User.GetSubjectId()!.Value), cancellationToken)).ToHttpResult())
            .WithName("ListAddresses")
            .WithSummary("عناويني")
            .RequireCustomer()
            .Produces<IReadOnlyList<AddressResponse>>()
            .ProducesCustomerProblems();

        addresses.MapPost("/", async (AddressRequest request, HttpContext http, ICommandHandler<CreateAddressCommand, Result<AddressResponse>> handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(new CreateAddressCommand(http.User.GetSubjectId()!.Value, request), cancellationToken))
                    .ToHttpResult(address => TypedResults.Created($"/api/v1/me/addresses/{address.Id}", address)))
            .WithName("CreateAddress")
            .WithSummary("إضافة عنوان")
            .RequireCustomer()
            .WithValidation<AddressRequest>()
            .Produces<AddressResponse>(StatusCodes.Status201Created)
            .ProducesCustomerProblems()
            .ProducesProblem(StatusCodes.Status409Conflict);

        addresses.MapPut("/{id:guid}", async (Guid id, AddressRequest request, HttpContext http, ICommandHandler<UpdateAddressCommand, Result<AddressResponse>> handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(new UpdateAddressCommand(http.User.GetSubjectId()!.Value, id, request), cancellationToken)).ToHttpResult())
            .WithName("UpdateAddress")
            .WithSummary("تعديل عنوان")
            .RequireCustomer()
            .WithValidation<AddressRequest>()
            .Produces<AddressResponse>()
            .ProducesCustomerProblems()
            .ProducesProblem(StatusCodes.Status404NotFound);

        addresses.MapDelete("/{id:guid}", async (Guid id, HttpContext http, ICommandHandler<DeleteAddressCommand, Result> handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(new DeleteAddressCommand(http.User.GetSubjectId()!.Value, id), cancellationToken)).ToHttpResult())
            .WithName("DeleteAddress")
            .WithSummary("حذف عنوان")
            .RequireCustomer()
            .Produces(StatusCodes.Status204NoContent)
            .ProducesCustomerProblems()
            .ProducesProblem(StatusCodes.Status404NotFound);

        return api;
    }
}
