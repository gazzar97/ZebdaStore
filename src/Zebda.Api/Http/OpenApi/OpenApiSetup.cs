using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using Zebda.Api.Http.Auth;
using Zebda.Api.Http.Idempotency;

namespace Zebda.Api.Http.OpenApi;

/// <summary>
/// OpenAPI document "v1": info, the two bearer schemes, per-operation security requirements, enums as strings and
/// the <c>code</c>/<c>traceId</c> members of Problem Details (docs/06 §1.1).
/// </summary>
public static class OpenApiSetup
{
    public static IServiceCollection AddZebdaOpenApi(this IServiceCollection services) =>
        services.AddOpenApi("v1", options =>
        {
            options.AddDocumentTransformer((document, _, _) =>
            {
                document.Info.Title = "Zebda API";
                document.Info.Version = "v1";
                document.Components ??= new OpenApiComponents();
                document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
                document.Components.SecuritySchemes[AuthSchemes.Customer] = Bearer("رمز دخول العميل (zebda-customer)");
                document.Components.SecuritySchemes[AuthSchemes.Admin] = Bearer("رمز دخول المسؤول (zebda-admin)");
                return Task.CompletedTask;
            });
            options.AddOperationTransformer(AddSecurityRequirement);
            options.AddOperationTransformer(AddConcurrencyHeaders);
            options.AddOperationTransformer(AddIdempotencyHeader);
            options.AddOperationTransformer(CatalogOpenApi.TransformAsync);
            options.AddOperationTransformer(PricingOpenApi.TransformAsync);
            options.AddOperationTransformer(GamificationOpenApi.TransformAsync);
            options.AddOperationTransformer(OrderingOpenApi.TransformAsync);
            options.AddOperationTransformer(AdminCustomersOpenApi.TransformAsync);
            options.AddDocumentTransformer(OrderingOpenApi.TransformDocumentAsync);
            options.AddDocumentTransformer(GamificationOpenApi.TransformDocumentAsync);
            options.AddDocumentTransformer(NotificationsOpenApi.TransformDocumentAsync);
            options.AddDocumentTransformer(AdminCustomersOpenApi.TransformDocumentAsync);
            options.AddDocumentTransformer(RewardsOpenApi.TransformDocumentAsync);
            options.AddSchemaTransformer(DescribeEnumsAndProblems);
            options.AddSchemaTransformer(DescribeDates);
        });

    private static OpenApiSecurityScheme Bearer(string description) => new()
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Description = description,
    };

    private static Task AddSecurityRequirement(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        var scheme = context.Description.ActionDescriptor.EndpointMetadata.OfType<BearerSchemeMetadata>().LastOrDefault();
        if (scheme is not null)
        {
            operation.Security ??= [];
            operation.Security.Add(new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference(scheme.Scheme, context.Document)] = [],
            });
        }

        return Task.CompletedTask;
    }

    private static Task AddIdempotencyHeader(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        if (context.Description.ActionDescriptor.EndpointMetadata.OfType<IdempotencyMetadata>().Any())
        {
            operation.Parameters ??= [];
            operation.Parameters.Add(new OpenApiParameter
            {
                Name = IdempotencyFilter.HeaderName,
                In = ParameterLocation.Header,
                Required = true,
                Description = "A new UUID per user action; a retry with the same key replays the stored response (docs/06 §1).",
                Schema = new OpenApiSchema { Type = JsonSchemaType.String, Format = "uuid" },
            });
        }

        return Task.CompletedTask;
    }

    private static Task AddConcurrencyHeaders(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        var metadata = context.Description.ActionDescriptor.EndpointMetadata.OfType<ConcurrencyMetadata>().LastOrDefault();
        if (metadata is null)
        {
            return Task.CompletedTask;
        }

        if (metadata.RequiresIfMatch)
        {
            operation.Parameters ??= [];
            operation.Parameters.Add(new OpenApiParameter
            {
                Name = "If-Match",
                In = ParameterLocation.Header,
                Required = true,
                Description = "The ETag of the version being edited (missing → 428, stale → 412).",
                Schema = new OpenApiSchema { Type = JsonSchemaType.String },
            });
        }

        if (metadata.ReturnsETag && operation.Responses is not null)
        {
            foreach (var (status, response) in operation.Responses)
            {
                if (status is "200" or "201" && response is OpenApiResponse concrete)
                {
                    concrete.Headers ??= new Dictionary<string, IOpenApiHeader>();
                    concrete.Headers["ETag"] = new OpenApiHeader
                    {
                        Description = "Version of the returned resource; send it back in If-Match.",
                        Schema = new OpenApiSchema { Type = JsonSchemaType.String },
                    };
                }
            }
        }

        return Task.CompletedTask;
    }

    private static Task DescribeEnumsAndProblems(OpenApiSchema schema, OpenApiSchemaTransformerContext context, CancellationToken cancellationToken)
    {
        var type = context.JsonTypeInfo.Type;
        if (type.IsEnum)
        {
            schema.Type = JsonSchemaType.String;
        }
        else if (Nullable.GetUnderlyingType(type) is { IsEnum: true })
        {
            // An enum that is only used as nullable becomes the component itself; its property already allows null next to the reference.
            schema.Type = JsonSchemaType.String;
            schema.Enum = schema.Enum?.Where(v => v is not null && !v.IsJsonNullSentinel()).ToList();
        }
        else if (type == typeof(ProblemDetails) || type == typeof(HttpValidationProblemDetails))
        {
            schema.Properties ??= new Dictionary<string, IOpenApiSchema>();
            schema.Properties[ProblemDetailsSetup.CodeKey] = new OpenApiSchema
            {
                Type = JsonSchemaType.String,
                Description = "Stable error code, e.g. auth.otp_invalid (docs/06 §1.1).",
            };
            schema.Properties[ProblemDetailsSetup.TraceIdKey] = new OpenApiSchema { Type = JsonSchemaType.String | JsonSchemaType.Null };
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// A type with its own converter (<see cref="Json.OffsetDateTimeConverter"/>) has an unknown schema. This writes the one that the
    /// built-in converter gives: <c>null</c> is allowed in a nullable body property, while an optional parameter is left out instead.
    /// </summary>
    private static Task DescribeDates(OpenApiSchema schema, OpenApiSchemaTransformerContext context, CancellationToken cancellationToken)
    {
        var type = context.JsonTypeInfo.Type;
        if (type == typeof(DateTimeOffset) || type == typeof(DateTimeOffset?))
        {
            schema.Type = context.JsonPropertyInfo?.PropertyType == typeof(DateTimeOffset?) ? JsonSchemaType.String | JsonSchemaType.Null : JsonSchemaType.String;
            schema.Format = "date-time";
        }

        return Task.CompletedTask;
    }
}
