using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using Zebda.Domain.Pricing;

namespace Zebda.Api.Http.OpenApi;

/// <summary>
/// Cart and pricing specifics the endpoint metadata cannot express: the admin <c>status</c> query string (bound as text
/// so an invalid value answers <c>errors.status</c>) is documented as the <c>MarketingStatus</c> enum, and the
/// <c>SetCartItem</c> (required) and <c>QuoteCart</c> (optional) bodies are the plain DTOs (the endpoints accept an empty body only to answer <c>errors.quantity</c> / use the defaults).
/// </summary>
internal static class PricingOpenApi
{
    public const string MarketingStatusSchema = nameof(MarketingStatus);

    public static async Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        switch (operation.OperationId)
        {
            case "AdminListPromotions" or "AdminListPromoCodes":
                if (operation.Parameters?.FirstOrDefault(p => p.Name == "status") is OpenApiParameter status)
                {
                    var schema = await context.GetOrCreateSchemaAsync(typeof(MarketingStatus), cancellationToken: cancellationToken);
                    context.Document!.AddComponent(MarketingStatusSchema, schema);
                    status.Schema = new OpenApiSchemaReference(MarketingStatusSchema, context.Document);
                }

                break;

            case "SetCartItem":
                PlainBody(operation, "SetCartItemRequest", required: true, context);
                break;

            case "QuoteCart":
                PlainBody(operation, "CartQuoteRequest", required: false, context);
                break;
        }
    }

    /// <summary>The body schema is the DTO itself, not <c>null | DTO</c> (the nullable parameter only serves empty-body handling).</summary>
    internal static void PlainBody(OpenApiOperation operation, string schemaName, bool required, OpenApiOperationTransformerContext context)
    {
        if (operation.RequestBody is not OpenApiRequestBody body || body.Content is null)
        {
            return;
        }

        body.Required = required;
        foreach (var media in body.Content.Values)
        {
            media.Schema = new OpenApiSchemaReference(schemaName, context.Document);
        }
    }
}
