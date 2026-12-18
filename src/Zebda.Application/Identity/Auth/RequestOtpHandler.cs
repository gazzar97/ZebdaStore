using System.Globalization;
using Microsoft.Extensions.Logging;
using Zebda.Application.Abstractions;
using Zebda.Application.Identity.Abstractions;
using Zebda.Application.Platform.Contracts;
using Zebda.Domain.Common;
using Zebda.Domain.Identity;

namespace Zebda.Application.Identity.Auth;

/// <summary>
/// <c>POST /auth/otp/request</c>: per-phone resend spacing and hourly limit (from the DB, serialised by a phone
/// lock), then a new challenge and an SMS (docs/06 §2.1).
/// </summary>
internal sealed partial class RequestOtpHandler(
    IUnitOfWork unitOfWork,
    IPhoneLock phoneLock,
    IOtpChallengeRepository challenges,
    IOtpCodeGenerator codeGenerator,
    IOtpHasher otpHasher,
    ISmsSender smsSender,
    IAppSettings appSettings,
    TimeProvider timeProvider,
    ILogger<RequestOtpHandler> logger) : ICommandHandler<RequestOtpCommand, Result<RequestOtpResponse>>
{
    private static readonly TimeSpan Window = TimeSpan.FromHours(1);

    public async Task<Result<RequestOtpResponse>> HandleAsync(RequestOtpCommand command, CancellationToken cancellationToken)
    {
        var parsed = PhoneNumber.Parse(command.Phone);
        if (parsed.IsFailure)
        {
            return parsed.Error;
        }

        var phone = parsed.Value;
        var settings = await appSettings.GetOtpAsync(cancellationToken);
        var ttl = TimeSpan.FromSeconds(settings.TtlSeconds);
        string code;
        OtpChallenge challenge;

        await using (var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken))
        {
            await phoneLock.LockAsync(phone.E164, cancellationToken);
            var now = timeProvider.GetUtcNow();

            var recent = await challenges.GetCreatedSinceAsync(phone.E164, now - Window, cancellationToken);
            var limit = CheckLimits(recent, now, settings);
            if (limit is not null)
            {
                LogRateLimited(logger, phone.Masked);
                return limit;
            }

            code = codeGenerator.Generate();
            challenge = OtpChallenge.Create(phone, otpHasher.Hash(code), now, ttl, command.Ip);
            challenges.Add(challenge);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        await smsSender.SendAsync(new SmsMessage(phone.E164, BuildText(code, ttl)), cancellationToken);
        LogChallengeCreated(logger, challenge.Id, phone.Masked);

        return new RequestOtpResponse(challenge.Id, settings.TtlSeconds, settings.ResendSeconds, phone.Masked);
    }

    /// <summary>Resend spacing first, then the rolling hourly limit; <c>null</c> when a new challenge is allowed.</summary>
    internal static Error? CheckLimits(IReadOnlyList<DateTimeOffset> recent, DateTimeOffset now, OtpSettings settings)
    {
        if (recent.Count == 0)
        {
            return null;
        }

        var resendAt = recent[^1] + TimeSpan.FromSeconds(settings.ResendSeconds);
        if (now < resendAt)
        {
            return IdentityErrors.OtpRateLimited(resendAt - now);
        }

        if (recent.Count >= settings.MaxPerHour)
        {
            var freedAt = recent[recent.Count - settings.MaxPerHour] + Window;
            return IdentityErrors.OtpRateLimited(freedAt > now ? freedAt - now : TimeSpan.FromSeconds(1));
        }

        return null;
    }

    /// <summary>SMS text of docs/06 §2.1.</summary>
    internal static string BuildText(string code, TimeSpan ttl) =>
        string.Create(
            CultureInfo.InvariantCulture,
            $"رمز التحقق في زبدة الهانم: {code}. صالح لمدة {(int)Math.Ceiling(ttl.TotalMinutes)} دقائق. لا تشاركه مع أي شخص.");

    [LoggerMessage(Level = LogLevel.Information, Message = "OTP challenge {ChallengeId} created for {MaskedPhone}")]
    private static partial void LogChallengeCreated(ILogger logger, Guid challengeId, string maskedPhone);

    [LoggerMessage(Level = LogLevel.Information, Message = "OTP request rate-limited for {MaskedPhone}")]
    private static partial void LogRateLimited(ILogger logger, string maskedPhone);
}
