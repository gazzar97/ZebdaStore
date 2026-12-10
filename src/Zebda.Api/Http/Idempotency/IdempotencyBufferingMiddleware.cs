namespace Zebda.Api.Http.Idempotency;

/// <summary>Enables request-body buffering for idempotent endpoints so the body can be hashed after model binding.</summary>
public sealed class IdempotencyBufferingMiddleware(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.GetEndpoint()?.Metadata.GetMetadata<IdempotencyMetadata>() is not null)
        {
            context.Request.EnableBuffering();
        }

        return next(context);
    }
}
