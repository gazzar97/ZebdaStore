namespace Zebda.Domain.Common;

/// <summary>Category of a domain error; the API maps each value to an HTTP status code.</summary>
public enum ErrorType
{
    Validation,
    Unauthorized,
    Forbidden,
    NotFound,
    Conflict,
    Unprocessable,

    /// <summary>Business rate limit (429); the error carries <see cref="Error.RetryAfter"/>.</summary>
    TooManyRequests,

    /// <summary>Optimistic-concurrency precondition failed (412).</summary>
    PreconditionFailed,

    /// <summary>The submitted payload (e.g. an image file) is larger than allowed (413).</summary>
    PayloadTooLarge,
}
