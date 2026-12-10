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
}
