using Zebda.Domain.Identity;

namespace Zebda.Domain.Tests.Identity;

/// <summary>D-055: verification flag, password and lockout of <see cref="Customer"/> (AC 2, 7, 17).</summary>
public class CustomerPasswordTests
{
    private const string Hash = "AQAAAAIAAYagAAAAEHash";

    private static readonly DateTimeOffset Now = new(2026, 12, 16, 10, 0, 0, TimeSpan.Zero);

    private static readonly TimeSpan Lockout = TimeSpan.FromMinutes(15);

    private static Customer New() => Customer.Register(PhoneNumber.Parse("01001234567").Value, SignupChannel.App, Now);

    [Fact]
    public void Register_IsNotVerified_AndHasNoPassword()
    {
        var customer = New();

        customer.IsVerified.ShouldBeFalse();
        customer.VerifiedAt.ShouldBeNull();
        customer.PasswordHash.ShouldBeNull();
        customer.PasswordSetAt.ShouldBeNull();
        customer.PasswordSet.ShouldBeFalse();
        customer.FailedLoginCount.ShouldBe(0);
        customer.LockoutUntil.ShouldBeNull();
    }

    [Fact]
    public void MarkVerified_FirstCall_SetsTheFlagAndTime()
    {
        var customer = New();

        customer.MarkVerified(Now.AddMinutes(1));

        customer.IsVerified.ShouldBeTrue();
        customer.VerifiedAt.ShouldBe(Now.AddMinutes(1));
        customer.UpdatedAt.ShouldBe(Now.AddMinutes(1));
    }

    [Fact]
    public void MarkVerified_LaterCalls_ChangeNothing()
    {
        var customer = New();
        customer.MarkVerified(Now.AddMinutes(1));

        customer.MarkVerified(Now.AddDays(3));

        customer.VerifiedAt.ShouldBe(Now.AddMinutes(1));
        customer.UpdatedAt.ShouldBe(Now.AddMinutes(1));
    }

    [Fact]
    public void SetPassword_StoresTheHash_AndClearsCountAndLockout()
    {
        var customer = New();
        customer.RecordFailedLogin(Now, 5, Lockout);
        customer.RecordFailedLogin(Now, 2, Lockout).ShouldBeTrue();

        customer.SetPassword(Hash, Now.AddMinutes(2));

        customer.PasswordHash.ShouldBe(Hash);
        customer.PasswordSet.ShouldBeTrue();
        customer.PasswordSetAt.ShouldBe(Now.AddMinutes(2));
        customer.FailedLoginCount.ShouldBe(0);
        customer.LockoutUntil.ShouldBeNull();
        customer.UpdatedAt.ShouldBe(Now.AddMinutes(2));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void SetPassword_WithoutAHash_Throws(string? hash) =>
        Should.Throw<ArgumentException>(() => New().SetPassword(hash!, Now));

    [Fact]
    public void RehashPassword_ReplacesTheHash_AndKeepsPasswordSetAt()
    {
        var customer = New();
        customer.SetPassword(Hash, Now);

        customer.RehashPassword("new-hash", Now.AddDays(1));

        customer.PasswordHash.ShouldBe("new-hash");
        customer.PasswordSetAt.ShouldBe(Now);
        customer.UpdatedAt.ShouldBe(Now.AddDays(1));
    }

    [Fact]
    public void RehashPassword_WithoutAPassword_Throws()
    {
        Should.Throw<InvalidOperationException>(() => New().RehashPassword("h", Now));
        Should.Throw<ArgumentException>(() => New().RehashPassword(string.Empty, Now));
    }

    [Fact]
    public void RecordFailedLogin_NthFailure_StartsTheLockout_AndResetsTheCount()
    {
        var customer = New();
        for (var i = 1; i < 5; i++)
        {
            customer.RecordFailedLogin(Now, 5, Lockout).ShouldBeFalse();
            customer.FailedLoginCount.ShouldBe(i);
            customer.IsLockedOut(Now).ShouldBeFalse();
        }

        customer.RecordFailedLogin(Now, 5, Lockout).ShouldBeTrue();

        customer.FailedLoginCount.ShouldBe(0);
        customer.LockoutUntil.ShouldBe(Now + Lockout);
        customer.IsLockedOut(Now).ShouldBeTrue();
        customer.RemainingLockout(Now.AddMinutes(5)).ShouldBe(TimeSpan.FromMinutes(10));
    }

    [Fact]
    public void Lockout_EndsExactlyAtLockoutUntil()
    {
        var customer = New();
        customer.RecordFailedLogin(Now, 1, Lockout).ShouldBeTrue();

        customer.IsLockedOut(Now + Lockout - TimeSpan.FromTicks(1)).ShouldBeTrue();
        customer.IsLockedOut(Now + Lockout).ShouldBeFalse();
        customer.RemainingLockout(Now + Lockout).ShouldBe(TimeSpan.Zero);
    }

    [Fact]
    public void RecordSuccessfulLogin_ClearsCountAndLockout()
    {
        var customer = New();
        customer.RecordFailedLogin(Now, 5, Lockout);
        customer.RecordFailedLogin(Now, 5, Lockout);

        customer.RecordSuccessfulLogin();

        customer.FailedLoginCount.ShouldBe(0);
        customer.LockoutUntil.ShouldBeNull();

        customer.RecordFailedLogin(Now, 1, Lockout);
        customer.RecordSuccessfulLogin();
        customer.LockoutUntil.ShouldBeNull();
    }

    [Fact]
    public void Anonymize_ClearsPasswordAndLockout_AndKeepsVerification()
    {
        var customer = New();
        customer.MarkVerified(Now);
        customer.SetPassword(Hash, Now);
        customer.RecordFailedLogin(Now, 5, Lockout);
        customer.RequestDeletion(Now).IsSuccess.ShouldBeTrue();
        customer.RecordFailedLogin(Now, 2, Lockout).ShouldBeTrue();
        customer.RecordFailedLogin(Now, 5, Lockout);

        customer.Anonymize(Now + Customer.DeletionGracePeriod).ShouldBeTrue();

        customer.PasswordHash.ShouldBeNull();
        customer.PasswordSetAt.ShouldBeNull();
        customer.PasswordSet.ShouldBeFalse();
        customer.LockoutUntil.ShouldBeNull();
        customer.FailedLoginCount.ShouldBe(0);
        customer.IsVerified.ShouldBeTrue();
        customer.VerifiedAt.ShouldBe(Now);
    }

    [Fact]
    public void PasswordHash_IsMarkedAuditIgnore() =>
        typeof(Customer).GetProperty(nameof(Customer.PasswordHash))!
            .IsDefined(typeof(Zebda.Domain.Common.AuditIgnoreAttribute), inherit: true)
            .ShouldBeTrue();
}
