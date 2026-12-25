using Zebda.Application.Gamification.Contracts;

namespace Zebda.Api.Endpoints.Gamification;

/// <summary>Campaigns for customers and guests (docs/06 §2.6): anonymous.</summary>
public static class CampaignEndpoints
{
    public const string Tag = "Campaigns";

    public static IEndpointRouteBuilder MapCampaignEndpoints(this IEndpointRouteBuilder api)
    {
        api.MapGet("/campaigns/active", async (IActiveCampaigns campaigns, CancellationToken cancellationToken) =>
                TypedResults.Ok(await campaigns.GetAsync(limit: null, cancellationToken)))
            .WithTags(Tag)
            .WithName("ListActiveCampaigns")
            .WithSummary("عروض الطلب الجماعي المتاحة الآن")
            .AllowAnonymous()
            .Produces<IReadOnlyList<ActiveCampaign>>()
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        return api;
    }
}
