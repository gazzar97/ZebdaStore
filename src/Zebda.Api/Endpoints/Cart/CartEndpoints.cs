using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Zebda.Api.Http;
using Zebda.Api.Http.Auth;
using Zebda.Api.Http.RateLimiting;
using Zebda.Application.Abstractions;
using Zebda.Application.Cart;
using Zebda.Application.Pricing.Contracts;
using Zebda.Domain.Common;

namespace Zebda.Api.Endpoints.Cart;

/// <summary>The customer's server-side cart and its quote (docs/06 §2.4); complete profile, policy <c>cart-quote</c>.</summary>
public static class CartEndpoints
{
    public const string Tag = "Cart";

    public static IEndpointRouteBuilder MapCartEndpoints(this IEndpointRouteBuilder api)
    {
        var cart = api.MapGroup("/cart").WithTags(Tag).RequireRateLimiting(RateLimitPolicies.CartAndQuote);

        cart.MapGet("/", async (HttpContext http, IQueryHandler<QuoteCartQuery, Quote> handler, CancellationToken cancellationToken) =>
                TypedResults.Ok(await handler.HandleAsync(new QuoteCartQuery(http.User.GetSubjectId()!.Value), cancellationToken)))
            .WithName("GetCart")
            .WithSummary("السلة مع حساب الأسعار (بدون كود خصم)")
            .RequireCustomer()
            .Produces<Quote>()
            .ProducesCartProblems();

        cart.MapPost("/quote", async (
                [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] CartQuoteRequest? request,
                HttpContext http,
                IQueryHandler<QuoteCartQuery, Quote> handler,
                CancellationToken cancellationToken) =>
            {
                request ??= new CartQuoteRequest();
                return await http.ValidateAsync(request)
                    ?? TypedResults.Ok(await handler.HandleAsync(
                        new QuoteCartQuery(http.User.GetSubjectId()!.Value, request.PromoCode, request.UseCredit ?? true),
                        cancellationToken));
            })
            .WithName("QuoteCart")
            .WithSummary("حساب السلة مع كود الخصم واستخدام الرصيد")
            .RequireCustomer()
            .Produces<Quote>()
            .ProducesValidationProblem()
            .ProducesCartProblems();

        cart.MapPut("/items/{variantId:guid}", async (
                Guid variantId,
                [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] SetCartItemRequest? request,
                HttpContext http,
                ICommandHandler<SetCartItemCommand, Result> handler,
                CancellationToken cancellationToken) =>
            {
                // A missing body is a missing quantity (400 errors.quantity), not a binding failure.
                request ??= new SetCartItemRequest(0);
                return await http.ValidateAsync(request)
                    ?? (await handler.HandleAsync(new SetCartItemCommand(http.User.GetSubjectId()!.Value, variantId, request.Quantity), cancellationToken)).ToHttpResult();
            })
            .WithName("SetCartItem")
            .WithSummary("تحديد كمية منتج في السلة (إضافة أو تعديل)")
            .RequireCustomer()
            .Produces(StatusCodes.Status204NoContent)
            .ProducesValidationProblem()
            .ProducesCartProblems()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        cart.MapDelete("/items/{variantId:guid}", async (Guid variantId, HttpContext http, ICommandHandler<RemoveCartItemCommand, Result> handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(new RemoveCartItemCommand(http.User.GetSubjectId()!.Value, variantId), cancellationToken)).ToHttpResult())
            .WithName("RemoveCartItem")
            .WithSummary("حذف منتج من السلة")
            .RequireCustomer()
            .Produces(StatusCodes.Status204NoContent)
            .ProducesCartProblems();

        cart.MapDelete("/", async (HttpContext http, ICommandHandler<ClearCartCommand, Result> handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(new ClearCartCommand(http.User.GetSubjectId()!.Value), cancellationToken)).ToHttpResult())
            .WithName("ClearCart")
            .WithSummary("تفريغ السلة")
            .RequireCustomer()
            .Produces(StatusCodes.Status204NoContent)
            .ProducesCartProblems();

        return api;
    }

    /// <summary>401, 403 (incomplete profile, blocked) and 429 (<c>cart-quote</c>).</summary>
    private static RouteHandlerBuilder ProducesCartProblems(this RouteHandlerBuilder builder) =>
        builder.ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);
}
