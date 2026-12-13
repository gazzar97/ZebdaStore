using Microsoft.Extensions.Options;
using Zebda.Application.Abstractions;
using Zebda.Application.Identity.Abstractions;
using Zebda.Application.Platform.Contracts;
using Zebda.Domain.Common;
using Zebda.Domain.Identity;

namespace Zebda.Application.Identity.Auth;

/// <summary>
/// <c>POST /auth/otp/verify</c>: checks the locked challenge (attempts are saved even on failure), finds or creates
/// the customer, registers the device and starts a refresh-token family (docs/06 §2.1).
/// </summary>
internal sealed class VerifyOtpHandler(
    IUnitOfWork unitOfWork,
    IPhoneLock phoneLock,
    IOtpChallengeRepository challenges,
    ICustomerRepository customers,
    IRefreshTokenRepository refreshTokens,
    IOtpHasher otpHasher,
    ITokenHasher tokenHasher,
    IRefreshTokenGenerator refreshTokenGenerator,
    IAccessTokenIssuer accessTokenIssuer,
    IAppSettings appSettings,
    IOptions<JwtOptions> jwtOptions,
    TimeProvider timeProvider) : ICommandHandler<VerifyOtpRequest, Result<CustomerAuthResponse>>
{
    public async Task<Result<CustomerAuthResponse>> HandleAsync(VerifyOtpRequest command, CancellationToken cancellationToken)
    {
        var code = OtpCode.Normalize(command.Code);
        if (code is null)
        {
            return IdentityErrors.OtpInvalid;
        }

        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var challenge = await challenges.GetForUpdateAsync(command.ChallengeId, cancellationToken);
        if (challenge is null)
        {
            return IdentityErrors.OtpExpired;
        }

        var now = timeProvider.GetUtcNow();
        var maxAttempts = (await appSettings.GetOtpAsync(cancellationToken)).MaxAttempts;
        var verification = challenge.Verify(otpHasher.Hash(code), now, maxAttempts);
        if (verification.IsFailure)
        {
            // The counted attempt must survive the failed request.
            await unitOfWork.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return verification.Error;
        }

        // Safe against AnonymiseCustomersJob only because (READ COMMITTED) the customer is read after this lock, which the job also takes.
        await phoneLock.LockAsync(challenge.PhoneE164, cancellationToken);
        var customer = await customers.GetByPhoneWithDevicesAsync(challenge.PhoneE164, cancellationToken);
        var isNew = false;
        if (customer is null)
        {
            var phone = PhoneNumber.Parse(challenge.PhoneE164).Value;
            customer = Customer.Register(phone, command.Platform == DevicePlatform.Web ? SignupChannel.Web : SignupChannel.App, now);
            customers.Add(customer);
            isNew = true;
        }
        else if (customer.Status == CustomerStatus.Blocked)
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return IdentityErrors.CustomerBlocked;
        }
        else
        {
            customer.ReactivateOnLogin(now);
        }

        customer.TouchDevice(tokenHasher.Hash(command.DeviceId), command.Platform.ToDomain(), now);

        var settings = jwtOptions.Value;
        var familyId = Guid.CreateVersion7();
        var refreshToken = refreshTokenGenerator.Generate();
        var stored = RefreshToken.Issue(
            customer.Id, familyId, tokenHasher.Hash(refreshToken), command.DeviceId, now, TimeSpan.FromDays(settings.CustomerRefreshTokenDays));
        refreshTokens.Add(stored);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        var access = accessTokenIssuer.IssueCustomer(customer.Id, familyId);
        return new CustomerAuthResponse(
            access.Token,
            access.ExpiresAt.UtcDateTime,
            refreshToken,
            stored.ExpiresAt.UtcDateTime,
            new AuthCustomer(customer.Id, customer.FullName, customer.ProfileComplete, isNew));
    }
}
