using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using Zebda.Application.Identity.AdminCustomers;
using Zebda.Domain.Identity;

namespace Zebda.Api.Http.OpenApi;

/// <summary>
/// Customers admin specifics (06 §3.4, P4 Part B): the text-bound <c>status</c> query string of <c>AdminListCustomers</c>
/// is documented as the <c>CustomerStatus</c> enum (bound as text so an invalid value answers <c>errors.status</c>), and
/// <c>AdminBlockCustomerRequest.reason</c> is required, not null, 1–200 characters after trimming.
/// </summary>
internal static class AdminCustomersOpenApi
{
    public const string CustomerStatusSchema = nameof(CustomerStatus);

    public static Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken) =>
        operation.OperationId == "AdminListCustomers"
            ? OrderingOpenApi.StatusParameterAsync(operation, context, typeof(CustomerStatus), CustomerStatusSchema, array: false, cancellationToken)
            : Task.CompletedTask;

    public static Task TransformDocumentAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        if (document.Components?.Schemas?.TryGetValue(nameof(AdminBlockCustomerRequest), out var request) == true
            && request is OpenApiSchema schema
            && schema.Properties is { } properties)
        {
            properties["reason"] = new OpenApiSchema { Type = JsonSchemaType.String, MinLength = 1, MaxLength = Customer.MaxBlockedReasonLength };
            schema.Required ??= new HashSet<string>();
            schema.Required.Add("reason");
        }

        return Task.CompletedTask;
    }
}
