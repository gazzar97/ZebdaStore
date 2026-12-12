using Microsoft.Net.Http.Headers;
using Zebda.Api.Http;
using Zebda.Api.Http.RateLimiting;
using Zebda.Application.Abstractions;
using Zebda.Application.Catalog;
using Zebda.Application.Catalog.Images;
using Zebda.Domain.Catalog;

namespace Zebda.Api.Endpoints.Catalog;

/// <summary>Image renditions (docs/06 §2.3): immutable WebP bytes with long-cache headers; own rate-limit policy.</summary>
public static class ImageEndpoints
{
    public const string Tag = "Images";
    public const string ContentType = "image/webp";
    public const string CacheControl = "public, max-age=31536000, immutable";

    public static IEndpointRouteBuilder MapImageEndpoints(this IEndpointRouteBuilder api)
    {
        api.MapGet("/images/{id:guid}/{size:regex(^(thumb|medium|large)$)}", GetImageAsync)
            .WithTags(Tag)
            .WithName("GetImage")
            .WithSummary("صورة بالمقاس المطلوب")
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.Images)
            .Produces(StatusCodes.Status200OK, contentType: ContentType, additionalContentTypes: [])
            .Produces(StatusCodes.Status304NotModified)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        return api;
    }

    private static async Task<IResult> GetImageAsync(
        Guid id,
        string size,
        HttpContext http,
        IQueryHandler<GetImageRenditionQuery, ImageRenditionData?> handler,
        CancellationToken cancellationToken)
    {
        if (!ImageSizes.TryParse(size, out var imageSize))
        {
            return CommonErrors.NotFound.ToProblem();
        }

        var etag = CatalogImageUrls.ETag(id, imageSize);
        var headers = http.Response.Headers;

        // Images are immutable and the ETag is derived from the id, so a matching validator needs no database read.
        if (IfNoneMatch(http.Request, etag))
        {
            headers.CacheControl = CacheControl;
            headers.ETag = etag;
            return TypedResults.StatusCode(StatusCodes.Status304NotModified);
        }

        var rendition = await handler.HandleAsync(new GetImageRenditionQuery(id, imageSize), cancellationToken);
        if (rendition is null)
        {
            return CommonErrors.NotFound.ToProblem();
        }

        headers.CacheControl = CacheControl;
        headers.ETag = etag;
        headers.XContentTypeOptions = "nosniff";

        return TypedResults.Bytes(rendition.Data, ContentType);
    }

    private static bool IfNoneMatch(HttpRequest request, string etag)
    {
        var values = request.Headers.IfNoneMatch;
        if (values.Count == 0 || !EntityTagHeaderValue.TryParseList(values, out var tags))
        {
            return false;
        }

        var current = new EntityTagHeaderValue(etag);
        return tags.Any(t => t.Equals(EntityTagHeaderValue.Any) || t.Compare(current, useStrongComparison: false));
    }
}
