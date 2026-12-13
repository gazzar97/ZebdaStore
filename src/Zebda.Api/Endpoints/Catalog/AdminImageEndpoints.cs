using Microsoft.AspNetCore.Mvc;
using Zebda.Api.Http;
using Zebda.Api.Http.Auth;
using Zebda.Application.Abstractions;
using Zebda.Application.Catalog.Images;
using Zebda.Application.Identity.Contracts;
using Zebda.Domain.Catalog;
using Zebda.Domain.Common;

namespace Zebda.Api.Endpoints.Catalog;

/// <summary><c>POST /admin/images</c> (docs/06 §3.2): multipart part <c>file</c>, body limit 6 MB, file limit 5 MB.</summary>
public static class AdminImageEndpoints
{
    /// <summary>Whole request body; larger bodies are rejected by the framework (413 <c>common.request_rejected</c>).</summary>
    public const long RequestBodyLimit = 6 * 1024 * 1024;

    public static IEndpointRouteBuilder MapAdminImageEndpoints(this IEndpointRouteBuilder api)
    {
        api.MapPost("/admin/images", UploadAsync)
            .WithTags(AdminCatalogEndpointExtensions.Tag)
            .WithName("AdminUploadImage")
            .WithSummary("رفع صورة")
            .RequireAdmin(Permissions.CatalogWrite)
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(RequestBodyLimit), new RequestFormLimitsAttribute { MultipartBodyLengthLimit = RequestBodyLimit })
            .Produces<UploadImageResponse>(StatusCodes.Status201Created)
            .Produces<UploadImageResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesAdminProblems()
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge);

        return api;
    }

    /// <summary>
    /// The form is read here (not bound as an <c>IFormFile</c> parameter) so an oversize body is answered with
    /// 413 <c>common.request_rejected</c> on every server: a declared length is checked before reading, and Kestrel's
    /// <see cref="RequestSizeLimitAttribute"/> / the multipart limit cover chunked bodies.
    /// </summary>
    private static async Task<IResult> UploadAsync(
        HttpRequest request,
        ICommandHandler<UploadImageCommand, Result<UploadImageResult>> handler,
        CancellationToken cancellationToken)
    {
        if (request.ContentLength > RequestBodyLimit)
        {
            return BodyTooLarge();
        }

        if (!request.HasFormContentType)
        {
            return CatalogErrors.ImageInvalid.ToProblem();
        }

        IFormFile? file;
        try
        {
            file = (await request.ReadFormAsync(cancellationToken)).Files.GetFile("file");
        }
        catch (BadHttpRequestException exception) when (exception.StatusCode == StatusCodes.Status413PayloadTooLarge)
        {
            return BodyTooLarge();
        }
        catch (InvalidDataException)
        {
            // A malformed multipart body (a chunked body above the limit fails earlier with the 413 above).
            return CatalogErrors.ImageInvalid.ToProblem();
        }

        if (file is null || file.Length == 0)
        {
            return CatalogErrors.ImageInvalid.ToProblem();
        }

        if (file.Length > CatalogImage.MaxByteLength)
        {
            return CatalogErrors.ImageTooLarge.ToProblem();
        }

        var content = new byte[file.Length];
        await using (var stream = file.OpenReadStream())
        {
            await stream.ReadExactlyAsync(content, cancellationToken);
        }

        return (await handler.HandleAsync(new UploadImageCommand(content), cancellationToken)).ToHttpResult(result =>
            result.Created
                ? TypedResults.Created(result.Image.LargeUrl, result.Image)
                : TypedResults.Ok(result.Image));
    }

    private static IResult BodyTooLarge() =>
        (CommonErrors.RequestRejected with { Status = StatusCodes.Status413PayloadTooLarge }).ToProblem();
}
