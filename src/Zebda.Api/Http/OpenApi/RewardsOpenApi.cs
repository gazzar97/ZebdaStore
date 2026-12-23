using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using Zebda.Application.Rewards.Admin;

namespace Zebda.Api.Http.OpenApi;

/// <summary>Rewards admin specifics (06 §3.4): <c>AdjustRewardsRequest.reason</c> is required, not null, 3–200 characters after trimming.</summary>
internal static class RewardsOpenApi
{
    public static Task TransformDocumentAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        if (document.Components?.Schemas?.TryGetValue(nameof(AdjustRewardsRequest), out var request) == true
            && request is OpenApiSchema schema
            && schema.Properties is { } properties)
        {
            properties["reason"] = new OpenApiSchema
            {
                Type = JsonSchemaType.String,
                MinLength = RewardAdjustmentLimits.MinReasonLength,
                MaxLength = RewardAdjustmentLimits.MaxReasonLength,
            };
        }

        return Task.CompletedTask;
    }
}
