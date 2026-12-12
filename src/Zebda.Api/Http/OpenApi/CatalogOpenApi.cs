using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using Zebda.Application.Catalog.Browse;
using Zebda.Domain.Catalog;

namespace Zebda.Api.Http.OpenApi;

/// <summary>
/// Catalogue specifics the endpoint metadata cannot express: the <c>sort</c> and admin <c>stock</c> query strings (bound as
/// text so an invalid value answers <c>errors.sort</c> / <c>errors.stock</c>) are documented as the <c>ProductSort</c> / <c>StockStatus</c> enums, and <c>GetImage</c> returns binary WebP.
/// </summary>
internal static class CatalogOpenApi
{
    public const string ProductSortSchema = nameof(ProductSort);

    public const string StockStatusSchema = nameof(StockStatus);

    public static async Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        switch (operation.OperationId)
        {
            case "ListProducts":
                var sort = operation.Parameters?.FirstOrDefault(p => p.Name == "sort");
                if (sort is OpenApiParameter parameter)
                {
                    var schema = await context.GetOrCreateSchemaAsync(typeof(ProductSort), cancellationToken: cancellationToken);
                    context.Document!.AddComponent(ProductSortSchema, schema);
                    parameter.Schema = new OpenApiSchemaReference(ProductSortSchema, context.Document);
                }

                break;

            case "AdminListProducts":
                if (operation.Parameters?.FirstOrDefault(p => p.Name == "stock") is OpenApiParameter stock)
                {
                    var schema = await context.GetOrCreateSchemaAsync(typeof(StockStatus), cancellationToken: cancellationToken);
                    context.Document!.AddComponent(StockStatusSchema, schema);
                    stock.Schema = new OpenApiSchemaReference(StockStatusSchema, context.Document);
                }

                break;

            case "GetImage":
                if (operation.Responses?.TryGetValue("200", out var ok) == true && ok is OpenApiResponse response)
                {
                    response.Description = "WebP";
                    response.Content = new Dictionary<string, OpenApiMediaType>
                    {
                        ["image/webp"] = new() { Schema = new OpenApiSchema { Type = JsonSchemaType.String, Format = "binary" } },
                    };
                }

                break;

            case "AdminUploadImage":
                // Inline binary part (generators do not recognise a $ref to the IFormFile component as a file).
                operation.RequestBody = new OpenApiRequestBody
                {
                    Required = true,
                    Content = new Dictionary<string, OpenApiMediaType>
                    {
                        ["multipart/form-data"] = new()
                        {
                            Schema = new OpenApiSchema
                            {
                                Type = JsonSchemaType.Object,
                                Required = new HashSet<string> { "file" },
                                Properties = new Dictionary<string, IOpenApiSchema>
                                {
                                    ["file"] = new OpenApiSchema { Type = JsonSchemaType.String, Format = "binary", Description = "JPEG, PNG or WebP, at most 5 MB." },
                                },
                            },
                        },
                    },
                };
                break;
        }
    }
}
