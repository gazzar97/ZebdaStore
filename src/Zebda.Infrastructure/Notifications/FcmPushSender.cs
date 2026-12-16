using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Zebda.Application.Identity.Contracts;
using Zebda.Application.Notifications.Abstractions;

namespace Zebda.Infrastructure.Notifications;

/// <summary>
/// FCM HTTP v1 adapter (04 §4.10, D-053): one <c>POST v1/projects/{projectId}/messages:send</c> per device token with
/// <c>notification {title, body}</c>, <c>data {notificationId, type, deepLink}</c> and
/// <c>android {priority: HIGH, notification {channel_id: "orders"}}</c>. <c>404 UNREGISTERED</c> and
/// <c>400 INVALID_ARGUMENT</c> → <see cref="PushDeliveryOutcome.InvalidToken"/>; anything else (other statuses, network
/// errors, the <c>TimeoutSeconds</c> timeout, no access token) → <see cref="PushDeliveryOutcome.Failed"/>. Never throws
/// for a per-target failure and never logs a token, a title or a body (device ids and FCM error codes only).
/// </summary>
public sealed partial class FcmPushSender(
    HttpClient httpClient,
    IFcmAccessTokenSource tokenSource,
    IOptions<NotificationsOptions> options,
    ILogger<FcmPushSender> logger) : IPushSender
{
    public const string BaseAddress = "https://fcm.googleapis.com/";
    public const string AndroidChannelId = "orders";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyList<PushDelivery>> SendAsync(PushMessage message, IReadOnlyList<PushTarget> targets, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(targets);
        if (targets.Count == 0)
        {
            return [];
        }

        string accessToken;
        try
        {
            accessToken = await tokenSource.GetAccessTokenAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            // The exception text of a credential failure may quote the JSON: log its type only.
            LogNoAccessToken(logger, message.NotificationId, ex.GetType().Name);
            return targets.Select(t => new PushDelivery(t, PushDeliveryOutcome.Failed)).ToList();
        }

        var uri = $"v1/projects/{Uri.EscapeDataString(options.Value.Push.Fcm.ProjectId ?? string.Empty)}/messages:send";
        var deliveries = new List<PushDelivery>(targets.Count);
        foreach (var target in targets)
        {
            var outcome = await SendOneAsync(uri, accessToken, message, target, cancellationToken);
            deliveries.Add(new PushDelivery(target, outcome));
        }

        LogSummary(
            logger,
            message.Type,
            message.NotificationId,
            message.CustomerId,
            deliveries.Count(d => d.Outcome == PushDeliveryOutcome.Sent),
            deliveries.Count(d => d.Outcome == PushDeliveryOutcome.InvalidToken),
            deliveries.Count(d => d.Outcome == PushDeliveryOutcome.Failed));
        return deliveries;
    }

    private async Task<PushDeliveryOutcome> SendOneAsync(string uri, string accessToken, PushMessage message, PushTarget target, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, uri) { Content = JsonContent.Create(Body(message, target), options: Json) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        try
        {
            using var response = await httpClient.SendAsync(request, cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                return PushDeliveryOutcome.Sent;
            }

            var error = await ReadErrorAsync(response, cancellationToken);
            var outcome = IsInvalidToken(response.StatusCode, error) ? PushDeliveryOutcome.InvalidToken : PushDeliveryOutcome.Failed;
            LogRejected(logger, message.NotificationId, target.DeviceId, (int)response.StatusCode, error?.Status ?? "-", error?.ErrorCode ?? "-", outcome);
            return outcome;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // HttpClient.Timeout (Notifications:Push:Fcm:TimeoutSeconds).
            LogTransportFailure(logger, message.NotificationId, target.DeviceId, "timeout");
            return PushDeliveryOutcome.Failed;
        }
        catch (HttpRequestException ex)
        {
            LogTransportFailure(logger, message.NotificationId, target.DeviceId, ex.HttpRequestError.ToString());
            return PushDeliveryOutcome.Failed;
        }
    }

    /// <summary>FCM: <c>404</c> with <c>UNREGISTERED</c>, or <c>400</c> with <c>INVALID_ARGUMENT</c>, means the token is unusable.</summary>
    private static bool IsInvalidToken(HttpStatusCode status, FcmError? error) => status switch
    {
        HttpStatusCode.NotFound => error is { ErrorCode: "UNREGISTERED" } or { Status: "UNREGISTERED" },
        HttpStatusCode.BadRequest => error is { Status: "INVALID_ARGUMENT" } or { ErrorCode: "INVALID_ARGUMENT" },
        _ => false,
    };

    private static object Body(PushMessage message, PushTarget target) => new
    {
        message = new
        {
            token = target.Token,
            notification = new { title = message.Title, body = message.Body },
            data = new Dictionary<string, string>
            {
                ["notificationId"] = message.NotificationId.ToString(),
                ["type"] = message.Type,
                ["deepLink"] = message.DeepLink,
            },
            android = new Dictionary<string, object>
            {
                ["priority"] = "HIGH",
                ["notification"] = new Dictionary<string, string> { ["channel_id"] = AndroidChannelId },
            },
        },
    };

    private static async Task<FcmError?> ReadErrorAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            var envelope = await response.Content.ReadFromJsonAsync<ErrorEnvelope>(Json, cancellationToken);
            if (envelope?.Error is not { } error)
            {
                return null;
            }

            var errorCode = error.Details?.Select(d => d.ErrorCode).FirstOrDefault(c => !string.IsNullOrEmpty(c));
            return new FcmError(error.Status, errorCode);
        }
        catch (JsonException)
        {
            return null;
        }
        catch (NotSupportedException)
        {
            // No JSON content type.
            return null;
        }
    }

    private sealed record FcmError(string? Status, string? ErrorCode);

    private sealed record ErrorEnvelope([property: JsonPropertyName("error")] ErrorBody? Error);

    private sealed record ErrorBody(
        [property: JsonPropertyName("status")] string? Status,
        [property: JsonPropertyName("details")] IReadOnlyList<ErrorDetail>? Details);

    private sealed record ErrorDetail([property: JsonPropertyName("errorCode")] string? ErrorCode);

    [LoggerMessage(Level = LogLevel.Information, Message = "Push {NotificationType} {NotificationId} to customer {CustomerId}: {Sent} sent, {InvalidTokens} invalid token(s), {Failed} failed")]
    private static partial void LogSummary(ILogger logger, string notificationType, Guid notificationId, Guid customerId, int sent, int invalidTokens, int failed);

    [LoggerMessage(Level = LogLevel.Warning, Message = "FCM rejected push {NotificationId} for device {DeviceId}: HTTP {StatusCode} {FcmStatus}/{FcmErrorCode} → {Outcome}")]
    private static partial void LogRejected(ILogger logger, Guid notificationId, Guid deviceId, int statusCode, string fcmStatus, string fcmErrorCode, PushDeliveryOutcome outcome);

    [LoggerMessage(Level = LogLevel.Warning, Message = "FCM push {NotificationId} for device {DeviceId} failed: {Reason}")]
    private static partial void LogTransportFailure(ILogger logger, Guid notificationId, Guid deviceId, string reason);

    [LoggerMessage(Level = LogLevel.Error, Message = "No FCM access token for push {NotificationId} ({ExceptionType}); every device is marked failed")]
    private static partial void LogNoAccessToken(ILogger logger, Guid notificationId, string exceptionType);
}
