using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using Zebda.Application.Notifications.Inbox;

namespace Zebda.Api.Http.OpenApi;

/// <summary>
/// Notifications specifics (06 §2.2, P4 Part B): <c>MarkNotificationsReadRequest.ids</c> carries 1–50 ids. Exactly one
/// of <c>ids</c> or <c>all: true</c> is checked at runtime (<c>400 errors.ids</c>); both stay optional in the schema.
/// </summary>
internal static class NotificationsOpenApi
{
    public static Task TransformDocumentAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        if (document.Components?.Schemas?.TryGetValue(nameof(MarkNotificationsReadRequest), out var request) == true
            && request is OpenApiSchema schema
            && schema.Properties?.TryGetValue("ids", out var ids) == true
            && ids is OpenApiSchema idsSchema)
        {
            idsSchema.MinItems = 1;
            idsSchema.MaxItems = MarkNotificationsReadRequestValidator.MaxIds;
        }

        return Task.CompletedTask;
    }
}
