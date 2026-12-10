namespace Zebda.Api.Endpoints;

/// <summary>
/// Extension point for mapping extra endpoints under <c>/api/v1</c>. Production registers none; integration tests
/// use it to add test-only endpoints without changing production code.
/// </summary>
public interface IApiEndpointsContributor
{
    void MapEndpoints(IEndpointRouteBuilder api);
}
