using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using Zebda.Application.Ordering;
using Zebda.Domain.Ordering;
using Zebda.Domain.Pricing;

namespace Zebda.Api.Http.OpenApi;

/// <summary>
/// Ordering specifics the endpoint metadata cannot express (Task Spec P4 Part A): the 409/422 responses of
/// <c>PlaceOrder</c> are <c>CheckoutProblem</c> (Problem Details + the optional <c>quote</c> of the <b>Q</b> codes, docs/06
/// §1.1); the text-bound <c>status</c> query strings and <c>toStatus</c> are documented as the <c>OrderStatus</c> /
/// <c>PromoCodeRedemptionStatus</c> enums (bound as text so an invalid value answers <c>errors.status</c> / <c>errors.toStatus</c>).
/// </summary>
internal static class OrderingOpenApi
{
    public const string CheckoutProblemSchema = "CheckoutProblem";

    public const string OrderStatusSchema = nameof(OrderStatus);

    public const string RedemptionStatusSchema = nameof(PromoCodeRedemptionStatus);

    public static async Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        switch (operation.OperationId)
        {
            case "PlaceOrder":
                await AddComponentAsync(context, typeof(OrderStatus), OrderStatusSchema, cancellationToken);
                AddCheckoutProblem(operation, context.Document!);
                break;

            case "ListOrders":
                await StatusParameterAsync(operation, context, typeof(OrderStatus), OrderStatusSchema, array: false, cancellationToken);
                break;

            case "AdminListOrders":
                await StatusParameterAsync(operation, context, typeof(OrderStatus), OrderStatusSchema, array: true, cancellationToken);
                break;

            case "AdminListPromoCodeRedemptions":
                await StatusParameterAsync(operation, context, typeof(PromoCodeRedemptionStatus), RedemptionStatusSchema, array: false, cancellationToken);
                break;

            case "AdminChangeOrderStatus":
                await AddComponentAsync(context, typeof(OrderStatus), OrderStatusSchema, cancellationToken);
                break;
        }
    }

    /// <summary>
    /// Request members bound leniently (so a missing or invalid value answers a field error) are documented as 06 defines
    /// them: <c>toStatus</c> is the required <c>OrderStatus</c> enum; <c>addressId</c>, <c>expectedTotal</c> and the cancel/return <c>reason</c> are required and not null.
    /// </summary>
    public static Task TransformDocumentAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        var schemas = document.Components?.Schemas;
        if (schemas is null)
        {
            return Task.CompletedTask;
        }

        if (schemas.TryGetValue(nameof(AdminChangeOrderStatusRequest), out var change) && change is OpenApiSchema changeSchema && changeSchema.Properties is { } changeProperties)
        {
            changeProperties["toStatus"] = new OpenApiSchemaReference(OrderStatusSchema, document);
            Require(changeSchema, "toStatus");
        }

        if (schemas.TryGetValue(nameof(PlaceOrderRequest), out var place) && place is OpenApiSchema placeSchema && placeSchema.Properties is { } placeProperties)
        {
            placeProperties["addressId"] = new OpenApiSchema { Type = JsonSchemaType.String, Format = "uuid" };
            placeProperties["expectedTotal"] = new OpenApiSchema { Type = JsonSchemaType.Integer, Format = "int64", Minimum = "0" };
            Require(placeSchema, "addressId");
            Require(placeSchema, "expectedTotal");
        }

        // Cancel and return need a reason (06 §2.5, §3.6): required, not null, 1–300 characters after trimming.
        foreach (var name in new[] { nameof(CancelOrderRequest), nameof(AdminOrderReasonRequest) })
        {
            if (schemas.TryGetValue(name, out var reason) && reason is OpenApiSchema reasonSchema && reasonSchema.Properties is { } reasonProperties)
            {
                reasonProperties["reason"] = new OpenApiSchema { Type = JsonSchemaType.String, MinLength = 1, MaxLength = Order.MaxReasonLength };
                Require(reasonSchema, "reason");
            }
        }

        return Task.CompletedTask;
    }

    private static void Require(OpenApiSchema schema, string property)
    {
        schema.Required ??= new HashSet<string>();
        schema.Required.Add(property);
    }

    private static void AddCheckoutProblem(OpenApiOperation operation, OpenApiDocument document)
    {
        document.AddComponent(CheckoutProblemSchema, new OpenApiSchema
        {
            Description = "Problem Details of POST /orders; the Q codes of docs/06 §1.1 carry the fresh quote.",
            AllOf =
            [
                new OpenApiSchemaReference("ProblemDetails", document),
                new OpenApiSchema
                {
                    Type = JsonSchemaType.Object,
                    Properties = new Dictionary<string, IOpenApiSchema>
                    {
                        ["quote"] = new OpenApiSchemaReference("Quote", document),
                    },
                },
            ],
        });

        foreach (var status in new[] { "409", "422" })
        {
            if (operation.Responses?.TryGetValue(status, out var response) == true && response is OpenApiResponse concrete && concrete.Content is { } content)
            {
                foreach (var media in content.Values)
                {
                    media.Schema = new OpenApiSchemaReference(CheckoutProblemSchema, document);
                }
            }
        }
    }

    internal static async Task StatusParameterAsync(
        OpenApiOperation operation,
        OpenApiOperationTransformerContext context,
        Type enumType,
        string schemaName,
        bool array,
        CancellationToken cancellationToken)
    {
        if (operation.Parameters?.FirstOrDefault(p => p.Name == "status") is not OpenApiParameter status)
        {
            return;
        }

        await AddComponentAsync(context, enumType, schemaName, cancellationToken);
        var reference = new OpenApiSchemaReference(schemaName, context.Document);
        status.Schema = array ? new OpenApiSchema { Type = JsonSchemaType.Array, Items = reference } : reference;
    }

    private static async Task AddComponentAsync(OpenApiOperationTransformerContext context, Type type, string name, CancellationToken cancellationToken)
    {
        var schema = await context.GetOrCreateSchemaAsync(type, cancellationToken: cancellationToken);
        context.Document!.AddComponent(name, schema);
    }
}
