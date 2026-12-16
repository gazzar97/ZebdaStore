using System.Reflection;
using System.Threading;
using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Zebda.Api.Endpoints;
using Zebda.Api.Http;
using Zebda.Api.Http.Idempotency;
using Zebda.Domain.Common;
using Zebda.Domain.Identity;

namespace Zebda.Api.IntegrationTests.Infrastructure;

public sealed record TestCreateRequest(string? Name, int Quantity);

public sealed class TestCreateRequestValidator : AbstractValidator<TestCreateRequest>
{
    public TestCreateRequestValidator()
    {
        RuleFor(r => r.Name).NotEmpty();
        RuleFor(r => r.Quantity).GreaterThan(0);
    }
}

public sealed record EchoRequest(string Value);

public sealed record EchoResponse(string Value, int Invocation);

public sealed class IdempotencyCounter
{
    private int _count;

    public int Count => Volatile.Read(ref _count);

    public int Increment() => Interlocked.Increment(ref _count);
}

/// <summary>Test-only endpoints under <c>/api/v1/test</c>.</summary>
public sealed class TestEndpoints : IApiEndpointsContributor
{
    public const string SecretMessage = "secret-internal-detail";

    public void MapEndpoints(IEndpointRouteBuilder api)
    {
        var test = api.MapGroup("/test");

        test.MapPost("/validated", (TestCreateRequest request) => TypedResults.Ok(request))
            .WithValidation<TestCreateRequest>();

        test.MapGet("/conflict", () => Result.Failure(Error.Conflict("test.conflict", "تعارض تجريبي", "detail for client")).ToHttpResult());

        test.MapGet("/result-ok", () => Result.Success(new EchoResponse("ok", 1)).ToHttpResult());

        test.MapGet("/throw", IResult () => throw new InvalidOperationException(SecretMessage));

        test.MapPost("/idempotent", (EchoRequest request, IdempotencyCounter counter) =>
            {
                var invocation = counter.Increment();
                return TypedResults.Created($"/api/v1/test/idempotent/{invocation}", new EchoResponse(request.Value, invocation));
            })
            .RequireIdempotencyKey();

        // Renders an IdentityErrors / CommonErrors member through the real Problem Details pipeline.
        test.MapGet("/identity-errors/{name}", (string name) => IdentityErrorsByName(name).ToProblem());
        test.MapGet("/catalog-errors/{name}", (string name) =>
            ((Error)typeof(Zebda.Domain.Catalog.CatalogErrors).GetField(name, BindingFlags.Public | BindingFlags.Static)!.GetValue(null)!).ToProblem());
        test.MapGet("/cart-errors/{name}", (string name) =>
            ((Error)typeof(Zebda.Domain.Cart.CartErrors).GetField(name, BindingFlags.Public | BindingFlags.Static)!.GetValue(null)!).ToProblem());
        test.MapGet("/pricing-errors/{name}", (string name) =>
            ((Error)typeof(Zebda.Domain.Pricing.PricingErrors).GetField(name, BindingFlags.Public | BindingFlags.Static)!.GetValue(null)!).ToProblem());
        test.MapGet("/order-errors/{name}", (string name) =>
            ((Error)typeof(Zebda.Domain.Ordering.OrderErrors).GetField(name, BindingFlags.Public | BindingFlags.Static)!.GetValue(null)!).ToProblem());
        test.MapGet("/checkout-errors/{name}", (string name) =>
            ((Error)typeof(Zebda.Domain.Ordering.CheckoutErrors).GetField(name, BindingFlags.Public | BindingFlags.Static)!.GetValue(null)!).ToProblem());
        test.MapGet("/common-errors/{name}", (string name) =>
            ((CommonError)typeof(CommonErrors).GetField(name, BindingFlags.Public | BindingFlags.Static)!.GetValue(null)!).ToProblem());
    }

    public static Error IdentityErrorsByName(string name) => name switch
    {
        nameof(IdentityErrors.OtpRateLimited) => IdentityErrors.OtpRateLimited(TimeSpan.FromSeconds(42.2)),
        nameof(IdentityErrors.AdminLockedOut) => IdentityErrors.AdminLockedOut(TimeSpan.FromMinutes(14)),
        nameof(IdentityErrors.CustomerLockedOut) => IdentityErrors.CustomerLockedOut(TimeSpan.FromMinutes(14)),
        _ => (Error)typeof(IdentityErrors).GetField(name, BindingFlags.Public | BindingFlags.Static)!.GetValue(null)!,
    };
}
