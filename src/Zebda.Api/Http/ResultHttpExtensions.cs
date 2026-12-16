using System.Globalization;
using Zebda.Domain.Common;

namespace Zebda.Api.Http;

/// <summary>Maps domain <see cref="Result"/> values to HTTP results; failures become Problem Details with <c>code</c>.</summary>
public static class ResultHttpExtensions
{
    public static IResult ToHttpResult(this Result result, Func<IResult>? onSuccess = null)
    {
        ArgumentNullException.ThrowIfNull(result);

        return result.IsSuccess
            ? onSuccess?.Invoke() ?? TypedResults.NoContent()
            : result.Error.ToProblem();
    }

    public static IResult ToHttpResult<T>(this Result<T> result, Func<T, IResult>? onSuccess = null)
    {
        ArgumentNullException.ThrowIfNull(result);

        return result.IsSuccess
            ? onSuccess?.Invoke(result.Value) ?? TypedResults.Ok(result.Value)
            : result.Error.ToProblem();
    }

    /// <summary>
    /// Problem Details for a domain error. Field errors produce a validation problem (<c>errors</c>); a
    /// <see cref="ErrorType.TooManyRequests"/> error also writes <c>Retry-After</c> (whole seconds, ≥ 1).
    /// </summary>
    public static IResult ToProblem(this Error error)
    {
        ArgumentNullException.ThrowIfNull(error);

        var extensions = new Dictionary<string, object?> { [ProblemDetailsSetup.CodeKey] = error.Code };
        if (error.Extensions is { } extra)
        {
            foreach (var (name, value) in extra)
            {
                // The reserved members (code, traceId, errors, RFC fields) always win.
                extensions.TryAdd(name, value);
            }
        }

        IResult problem = error.FieldErrors is { Count: > 0 } fieldErrors
            ? TypedResults.ValidationProblem(
                fieldErrors.ToDictionary(e => e.Key, e => e.Value, StringComparer.Ordinal),
                detail: error.Detail,
                title: error.Title,
                extensions: extensions)
            : TypedResults.Problem(detail: error.Detail, statusCode: ToStatusCode(error.Type), title: error.Title, extensions: extensions);

        return error is { Type: ErrorType.TooManyRequests, RetryAfter: { } retryAfter }
            ? new RetryAfterResult(problem, retryAfter)
            : problem;
    }

    public static int ToStatusCode(ErrorType type) => type switch
    {
        ErrorType.Validation => StatusCodes.Status400BadRequest,
        ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
        ErrorType.Forbidden => StatusCodes.Status403Forbidden,
        ErrorType.NotFound => StatusCodes.Status404NotFound,
        ErrorType.Conflict => StatusCodes.Status409Conflict,
        ErrorType.Unprocessable => StatusCodes.Status422UnprocessableEntity,
        ErrorType.TooManyRequests => StatusCodes.Status429TooManyRequests,
        ErrorType.PreconditionFailed => StatusCodes.Status412PreconditionFailed,
        ErrorType.PayloadTooLarge => StatusCodes.Status413PayloadTooLarge,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown error type."),
    };

    /// <summary>Whole seconds, rounded up, at least 1.</summary>
    public static int RetryAfterSeconds(TimeSpan retryAfter) => Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds));

    /// <summary>Writes <c>Retry-After</c> and then the wrapped result.</summary>
    internal sealed class RetryAfterResult(IResult inner, TimeSpan retryAfter) : IResult
    {
        public Task ExecuteAsync(HttpContext httpContext)
        {
            ArgumentNullException.ThrowIfNull(httpContext);

            httpContext.Response.Headers.RetryAfter = RetryAfterSeconds(retryAfter).ToString(CultureInfo.InvariantCulture);
            return inner.ExecuteAsync(httpContext);
        }
    }
}
