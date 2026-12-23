using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using Zebda.Domain.Gamification.Campaigns;

namespace Zebda.Api.Http.OpenApi;

/// <summary>
/// The campaign list's <c>status</c> query string is bound as text, so an invalid value answers <c>errors.status</c>; it
/// is documented as the <c>CampaignStatus</c> enum.
/// </summary>
internal static class GamificationOpenApi
{
    public static async Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        if (operation.OperationId == "AdminListCampaigns"
            && operation.Parameters?.FirstOrDefault(p => p.Name == "status") is OpenApiParameter status)
        {
            var schema = await context.GetOrCreateSchemaAsync(typeof(CampaignStatus), cancellationToken: cancellationToken);
            context.Document!.AddComponent(nameof(CampaignStatus), schema);
            status.Schema = new OpenApiSchemaReference(nameof(CampaignStatus), context.Document);
        }
    }
}
