using System.Security.Cryptography;
using Zebda.Domain.Identity;

namespace Zebda.Domain.Tests.Identity;

public class OtpChallengeTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 10, 0, 0, TimeSpan.Zero);
    private static readonly byte[] Hash = SHA256.HashData("123456"u8);
    private static readonly byte[] Wrong = SHA256.HashData("000000"u8);

    private static OtpChallenge New() =>
        OtpChallenge.Create(PhoneNumber.Parse("01001234567").Value, Hash, Now, TimeSpan.FromMinutes(5), "10.0.0.1");

    [Fact]
    public void Create_SetsExpiryAndIp()
    {
        var challenge = New();

        challenge.PhoneE164.ShouldBe("+201001234567");
        challenge.ExpiresAt.ShouldBe(Now.AddMinutes(5));
        challenge.CreatedAt.ShouldBe(Now);
        challenge.RequestIp.ShouldBe("10.0.0.1");
        challenge.Attempts.ShouldBe(0);
        challenge.Id.ShouldNotBe(Guid.Empty);
    }

    [Fact]
    public void CorrectCode_ConsumesTheChallenge_AndCannotBeReused()
    {
        var challenge = New();

        challenge.Verify(Hash, Now.AddMinutes(1), 5).IsSuccess.ShouldBeTrue();
        challenge.ConsumedAt.ShouldBe(Now.AddMinutes(1));

        challenge.Verify(Hash, Now.AddMinutes(2), 5).Error.ShouldBe(IdentityErrors.OtpExpired);
    }

    [Fact]
    public void WrongCode_CountsTheAttempt()
    {
        var challenge = New();

        challenge.Verify(Wrong, Now, 5).Error.ShouldBe(IdentityErrors.OtpInvalid);

        challenge.Attempts.ShouldBe(1);
        challenge.ConsumedAt.ShouldBeNull();
    }

    [Fact]
    public void AfterMaxAttempts_EvenTheCorrectCodeIsRefused_AndAttemptsStop()
    {
        var challenge = New();
        for (var i = 0; i < 5; i++)
        {
            challenge.Verify(Wrong, Now, 5);
        }

        challenge.Verify(Hash, Now, 5).Error.ShouldBe(IdentityErrors.OtpTooManyAttempts);
        challenge.Verify(Wrong, Now, 5).Error.ShouldBe(IdentityErrors.OtpTooManyAttempts);
        challenge.Attempts.ShouldBe(5);
    }

    [Fact]
    public void AtOrAfterExpiry_IsExpired_WithoutCountingAttempts()
    {
        var challenge = New();

        challenge.IsExpired(Now.AddMinutes(5).AddTicks(-1)).ShouldBeFalse();
        challenge.IsExpired(Now.AddMinutes(5)).ShouldBeTrue();
        challenge.Verify(Wrong, Now.AddMinutes(5), 5).Error.ShouldBe(IdentityErrors.OtpExpired);
        challenge.Attempts.ShouldBe(0);
    }
}
