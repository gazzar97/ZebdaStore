using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Zebda.Application.Abstractions;

namespace Zebda.Api.Http.Idempotency;

/// <summary>
/// <c>Idempotency-Key</c> handling (docs/06 §1): the first request with a key runs and its response is stored for
/// 24 h; the same key with the same request replays it; a different request → 422; still running → 409;
/// missing/invalid key → 400.
/// </summary>
public sealed class IdempotencyFilter : IEndpointFilter
{
    public const string HeaderName = "Idempotency-Key";

    /// <summary><c>HttpContext.Items</c> key of the validated, normalised key (UUID "D" format) for handlers that store it (checkout, reward credit, stock).</summary>
    public const string ItemKey = "Zebda.IdempotencyKey";

    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        var http = context.HttpContext;
        var headerValues = http.Request.Headers[HeaderName];
        if (headerValues.Count != 1 || !Guid.TryParse(headerValues[0], out var keyValue))
        {
            return CommonErrors.IdempotencyKeyMissing.ToProblem();
        }

        var services = http.RequestServices;
        var actor = services.GetRequiredService<ICurrentActor>();
        var store = services.GetRequiredService<IIdempotencyStore>();

        var key = keyValue.ToString("D");
        var route = (http.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText ?? http.Request.Path.Value ?? string.Empty;
        var scope = $"{actor.Id?.ToString() ?? "anonymous"}:{http.Request.Method} {route}";
        var requestHash = await ComputeRequestHashAsync(http.Request, http.RequestAborted);

        var begin = await store.TryBeginAsync(scope, key, requestHash, http.RequestAborted);
        switch (begin.Status)
        {
            case IdempotencyBeginStatus.RequestMismatch:
                return CommonErrors.IdempotencyKeyReused.ToProblem();
            case IdempotencyBeginStatus.InProgress:
                return CommonErrors.IdempotencyInProgress.ToProblem();
            case IdempotencyBeginStatus.Completed:
                return new BufferedResponseResult(
                    begin.ResponseStatus!.Value,
                    begin.ResponseStatus >= StatusCodes.Status400BadRequest ? "application/problem+json" : "application/json",
                    begin.ResponseBody is null ? [] : Encoding.UTF8.GetBytes(begin.ResponseBody));
        }

        var token = begin.Token ?? throw new InvalidOperationException("A started idempotent request must carry its row token.");
        http.Items[ItemKey] = key;
        BufferedResponseResult response;
        try
        {
            var result = await next(context);
            response = await ExecuteToBufferAsync(http, result);
        }
        catch
        {
            await store.AbandonAsync(scope, key, token, CancellationToken.None);
            throw;
        }

        if (response.StatusCode >= StatusCodes.Status500InternalServerError)
        {
            await store.AbandonAsync(scope, key, token, CancellationToken.None);
        }
        else
        {
            await store.CompleteAsync(scope, key, token, response.StatusCode, ToJsonOrNull(response), CancellationToken.None);
        }

        return response;
    }

    private static async Task<string> ComputeRequestHashAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        if (!request.Body.CanSeek)
        {
            throw new InvalidOperationException(
                $"{nameof(IdempotencyBufferingMiddleware)} must run before idempotent endpoints so the body can be hashed.");
        }

        request.Body.Position = 0;
        using var body = new MemoryStream();
        await request.Body.CopyToAsync(body, cancellationToken);
        request.Body.Position = 0;

        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(Encoding.UTF8.GetBytes($"{request.Method}\n{request.Path}{request.QueryString}\n"));
        hash.AppendData(body.GetBuffer(), 0, (int)body.Length);
        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }

    private static async Task<BufferedResponseResult> ExecuteToBufferAsync(HttpContext http, object? result)
    {
        var httpResult = result switch
        {
            IResult r => r,
            null => TypedResults.Empty,
            _ => TypedResults.Ok(result),
        };

        // The work is done, so its answer must be captured completely even when the client has gone: ASP.NET Core would silently stop
        // writing it, and an empty answer would be stored and replayed.
        var originalBody = http.Response.Body;
        var originalAborted = http.RequestAborted;
        using var buffer = new MemoryStream();
        http.Response.Body = buffer;
        http.RequestAborted = CancellationToken.None;
        try
        {
            await httpResult.ExecuteAsync(http);
        }
        finally
        {
            http.Response.Body = originalBody;
            http.RequestAborted = originalAborted;
        }

        return new BufferedResponseResult(http.Response.StatusCode, http.Response.ContentType, buffer.ToArray());
    }

    private static string? ToJsonOrNull(BufferedResponseResult response)
    {
        if (response.Body.Length == 0)
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(response.Body);
            return Encoding.UTF8.GetString(response.Body);
        }
        catch (JsonException)
        {
            // Non-JSON bodies are stored as a JSON string so they can still be replayed.
            return JsonSerializer.Serialize(Encoding.UTF8.GetString(response.Body));
        }
    }
}

/// <summary>Writes a captured (or replayed) response.</summary>
internal sealed class BufferedResponseResult(int statusCode, string? contentType, byte[] body) : IResult
{
    public int StatusCode { get; } = statusCode;

    public byte[] Body { get; } = body;

    public async Task ExecuteAsync(HttpContext httpContext)
    {
        ArgumentNullException.ThrowIfNull(httpContext);

        httpContext.Response.StatusCode = StatusCode;
        if (Body.Length > 0)
        {
            httpContext.Response.ContentType = contentType;
            httpContext.Response.ContentLength = Body.Length;
            await httpContext.Response.Body.WriteAsync(Body, httpContext.RequestAborted);
        }
    }

    public override string ToString() => StatusCode.ToString(CultureInfo.InvariantCulture);
}

public static class IdempotencyEndpointExtensions
{
    /// <summary>Requires an <c>Idempotency-Key</c> header (UUID) for this endpoint (docs/06 §1).</summary>
    public static RouteHandlerBuilder RequireIdempotencyKey(this RouteHandlerBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        return builder
            .WithMetadata(new IdempotencyMetadata())
            .AddEndpointFilter<IdempotencyFilter>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
    }
}
