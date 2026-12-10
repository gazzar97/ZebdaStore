using System.Globalization;
using Microsoft.Net.Http.Headers;

namespace Zebda.Api.Http.Auth;

/// <summary>Strong <c>ETag</c>s derived from the row version (<c>"81234"</c>) and <c>If-Match</c> parsing (docs/06 §1).</summary>
public static class ETags
{
    public static string Format(uint version) => $"\"{version.ToString(CultureInfo.InvariantCulture)}\"";

    public static void SetETag(this HttpResponse response, uint version)
    {
        ArgumentNullException.ThrowIfNull(response);
        response.Headers.ETag = Format(version);
    }

    /// <summary>Missing → 428 <c>common.precondition_required</c>; malformed → 412 <c>common.precondition_failed</c>.</summary>
    public static bool TryGetIfMatch(this HttpRequest request, out uint version, out IResult? problem)
    {
        ArgumentNullException.ThrowIfNull(request);

        version = 0;
        problem = null;
        var values = request.Headers.IfMatch;
        if (values.Count == 0 || string.IsNullOrWhiteSpace(values.ToString()))
        {
            problem = CommonErrors.PreconditionRequired.ToProblem();
            return false;
        }

        if (values.Count != 1
            || !EntityTagHeaderValue.TryParse(values[0], out var tag)
            || tag.IsWeak
            || !uint.TryParse(tag.Tag.AsSpan().Trim('"'), NumberStyles.None, CultureInfo.InvariantCulture, out version))
        {
            problem = CommonErrors.PreconditionFailed.ToProblem();
            return false;
        }

        return true;
    }
}

/// <summary>OpenAPI metadata: the operation returns an <c>ETag</c> and/or requires <c>If-Match</c> (docs/06 §1).</summary>
public sealed record ConcurrencyMetadata(bool ReturnsETag, bool RequiresIfMatch);

public static class ConcurrencyEndpointExtensions
{
    /// <summary>Documents the <c>ETag</c> response header.</summary>
    public static RouteHandlerBuilder WithETag(this RouteHandlerBuilder builder) =>
        builder.WithMetadata(new ConcurrencyMetadata(ReturnsETag: true, RequiresIfMatch: false));

    /// <summary>Documents the required <c>If-Match</c> request header and the <c>ETag</c> response header.</summary>
    public static RouteHandlerBuilder WithIfMatch(this RouteHandlerBuilder builder) =>
        builder.WithMetadata(new ConcurrencyMetadata(ReturnsETag: true, RequiresIfMatch: true));
}
