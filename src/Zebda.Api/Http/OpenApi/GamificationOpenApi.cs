using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using Zebda.Application.Gamification.Groups;
using Zebda.Application.Ordering.Contracts;
using Zebda.Domain.Gamification;
using Zebda.Domain.Gamification.Campaigns;
using Zebda.Domain.Gamification.Groups;

namespace Zebda.Api.Http.OpenApi;

/// <summary>
/// Gamification specifics the endpoint metadata cannot express. The <c>status</c> query strings are bound as text, so an invalid value
/// answers <c>errors.status</c>; they are documented as enums. <c>SetGroupOrderItem</c> and <c>CreateGroupOrder</c> accept an empty body
/// only to answer a field error, so the body is documented as required. The <c>409</c> of create and join is a <c>GroupProblem</c>.
/// </summary>
internal static class GamificationOpenApi
{
    public const string GroupProblemSchema = "GroupProblem";

    public static async Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        switch (operation.OperationId)
        {
            case "AdminListCampaigns":
                await OrderingOpenApi.StatusParameterAsync(operation, context, typeof(CampaignStatus), nameof(CampaignStatus), array: false, cancellationToken);
                break;

            case "ListMyGroupOrders":
                await OrderingOpenApi.StatusParameterAsync(operation, context, typeof(GroupOrderStatus), nameof(GroupOrderStatus), array: false, cancellationToken);
                break;

            case "SetGroupOrderItem":
                PricingOpenApi.PlainBody(operation, nameof(SetGroupItemRequest), required: true, context);
                break;

            case "CreateGroupOrder":
                PricingOpenApi.PlainBody(operation, nameof(CreateGroupOrderRequest), required: true, context);
                AddGroupProblem(operation, context.Document!);
                break;

            case "JoinGroupOrder":
                AddGroupProblem(operation, context.Document!);
                break;
        }
    }

    /// <summary>
    /// <c>campaignId</c> is not null. <c>orderStatus</c> is the <c>OrderStatus</c> of the order endpoints: the contract enum
    /// of the Ordering module has the same names and stays inside the server.
    /// </summary>
    public static Task TransformDocumentAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        if (document.Components?.Schemas is not { } schemas)
        {
            return Task.CompletedTask;
        }

        if (schemas.TryGetValue(nameof(CreateGroupOrderRequest), out var create) && create is OpenApiSchema { Properties: { } createProperties })
        {
            createProperties["campaignId"] = new OpenApiSchema { Type = JsonSchemaType.String, Format = "uuid" };
        }

        if (schemas.TryGetValue(nameof(GroupOrderResponse), out var group) && group is OpenApiSchema { Properties: { } groupProperties })
        {
            groupProperties["orderStatus"] = new OpenApiSchema
            {
                OneOf = [new OpenApiSchema { Type = JsonSchemaType.Null }, new OpenApiSchemaReference(OrderingOpenApi.OrderStatusSchema, document)],
            };
            schemas.Remove(nameof(OrderStatusKind));
        }

        return Task.CompletedTask;
    }

    private static void AddGroupProblem(OpenApiOperation operation, OpenApiDocument document)
    {
        document.AddComponent(GroupProblemSchema, new OpenApiSchema
        {
            Description = "Problem Details of a group order; the G codes of docs/06 §1.1 carry the id of the group the caller is already in.",
            AllOf =
            [
                new OpenApiSchemaReference("ProblemDetails", document),
                new OpenApiSchema
                {
                    Type = JsonSchemaType.Object,
                    Properties = new Dictionary<string, IOpenApiSchema>
                    {
                        [GroupErrors.GroupOrderIdExtension] = new OpenApiSchema { Type = JsonSchemaType.String, Format = "uuid" },
                    },
                },
            ],
        });

        if (operation.Responses?.TryGetValue("409", out var response) == true && response is OpenApiResponse { Content: { } content })
        {
            foreach (var media in content.Values)
            {
                media.Schema = new OpenApiSchemaReference(GroupProblemSchema, document);
            }
        }
    }
}
