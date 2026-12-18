using Zebda.Api.Http;
using Zebda.Api.Http.Auth;
using Zebda.Application.Abstractions;
using Zebda.Application.Notifications.Inbox;
using Zebda.Domain.Common;

namespace Zebda.Api.Endpoints.Notifications;

/// <summary>The customer's in-app notifications (docs/06 §2.2, P4); customer token with a complete profile, default limiter.</summary>
public static class NotificationEndpoints
{
    public const string Tag = "Notifications";

    public static IEndpointRouteBuilder MapNotificationEndpoints(this IEndpointRouteBuilder api)
    {
        var notifications = api.MapGroup("/me/notifications").WithTags(Tag);

        notifications.MapGet("/", async (HttpContext http, IQueryHandler<ListNotificationsQuery, NotificationsResponse> handler, CancellationToken cancellationToken) =>
                TypedResults.Ok(await handler.HandleAsync(new ListNotificationsQuery(http.User.GetSubjectId()!.Value), cancellationToken)))
            .WithName("ListNotifications")
            .WithSummary("إشعاراتي")
            .RequireCustomer()
            .Produces<NotificationsResponse>()
            .ProducesNotificationProblems();

        notifications.MapPost("/read", async (MarkNotificationsReadRequest request, HttpContext http, ICommandHandler<MarkNotificationsReadCommand, Result> handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(new MarkNotificationsReadCommand(http.User.GetSubjectId()!.Value, request), cancellationToken)).ToHttpResult())
            .WithName("MarkNotificationsRead")
            .WithSummary("تعليم الإشعارات كمقروءة")
            .RequireCustomer()
            .WithValidation<MarkNotificationsReadRequest>()
            .Produces(StatusCodes.Status204NoContent)
            .ProducesValidationProblem()
            .ProducesNotificationProblems();

        return api;
    }

    /// <summary>401, 403 (incomplete profile, blocked) and 429.</summary>
    private static RouteHandlerBuilder ProducesNotificationProblems(this RouteHandlerBuilder builder) =>
        builder.ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);
}
