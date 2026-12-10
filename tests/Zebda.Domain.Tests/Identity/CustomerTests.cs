using Zebda.Domain.Identity;

namespace Zebda.Domain.Tests.Identity;

public class CustomerTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 10, 0, 0, TimeSpan.Zero);

    private static Customer New() => Customer.Register(PhoneNumber.Parse("01001234567").Value, SignupChannel.App, Now);

    [Fact]
    public void Register_CreatesAnActiveCustomerWithoutAProfile()
    {
        var customer = New();

        customer.PhoneE164.ShouldBe("+201001234567");
        customer.Status.ShouldBe(CustomerStatus.Active);
        customer.SignupChannel.ShouldBe(SignupChannel.App);
        customer.ProfileComplete.ShouldBeFalse();
        customer.CreatedAt.ShouldBe(Now);
    }

    [Theory]
    [InlineData("  أحمد    علي  ", "أحمد علي")]
    [InlineData("منى\tحسن", "منى حسن")]
    [InlineData(null, "")]
    [InlineData("   ", "")]
    public void NormalizeFullName_TrimsAndCollapses(string? input, string expected) =>
        Customer.NormalizeFullName(input).ShouldBe(expected);

    [Theory]
    [InlineData(" Ahmed@Example.COM ", "ahmed@example.com")]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void NormalizeEmail_LowerCasesOrClears(string? input, string? expected) =>
        Customer.NormalizeEmail(input).ShouldBe(expected);

    [Fact]
    public void UpdateProfile_CompletesTheProfile()
    {
        var customer = New();

        customer.UpdateProfile("  سارة  محمد ", "Sara@Mail.com", Now.AddMinutes(1));

        customer.FullName.ShouldBe("سارة محمد");
        customer.Email.ShouldBe("sara@mail.com");
        customer.ProfileComplete.ShouldBeTrue();
        customer.UpdatedAt.ShouldBe(Now.AddMinutes(1));
    }

    [Fact]
    public void RequestDeletion_FromActive_ClearsPushTokens_AndIsIdempotent()
    {
        var customer = New();
        customer.RegisterDevice([1, 2], DevicePlatform.Android, "fcm", Now);

        customer.RequestDeletion(Now.AddHours(1)).IsSuccess.ShouldBeTrue();
        customer.RequestDeletion(Now.AddHours(2)).IsSuccess.ShouldBeTrue();

        customer.Status.ShouldBe(CustomerStatus.PendingDeletion);
        customer.DeletionRequestedAt.ShouldBe(Now.AddHours(1));
        customer.Devices.Single().FcmToken.ShouldBeNull();
    }

    [Fact]
    public void RequestDeletion_WhenBlocked_Fails()
    {
        var customer = New();
        Block(customer);

        customer.RequestDeletion(Now).Error.ShouldBe(IdentityErrors.CustomerBlocked);
        customer.Status.ShouldBe(CustomerStatus.Blocked);
    }

    [Fact]
    public void ReactivateOnLogin_OnlyAffectsPendingDeletion()
    {
        var customer = New();
        customer.ReactivateOnLogin(Now).ShouldBeFalse();

        customer.RequestDeletion(Now);
        customer.ReactivateOnLogin(Now.AddDays(3)).ShouldBeTrue();

        customer.Status.ShouldBe(CustomerStatus.Active);
        customer.DeletionRequestedAt.ShouldBeNull();
    }

    [Fact]
    public void Anonymize_BeforeTheGracePeriod_DoesNothing()
    {
        var customer = New();
        customer.RequestDeletion(Now);

        customer.Anonymize(Now.AddDays(30).AddTicks(-1)).ShouldBeFalse();
        customer.Status.ShouldBe(CustomerStatus.PendingDeletion);
        New().Anonymize(Now.AddDays(31)).ShouldBeFalse();
    }

    [Fact]
    public void Anonymize_AfterTheGracePeriod_TombstonesAndRaisesTheEventOnce()
    {
        var customer = New();
        customer.UpdateProfile("أحمد علي", "a@b.com", Now);
        customer.AddAddress(AddressDetails.Create("البيت", "القاهرة", "المعادي", "شارع 9"), false, Now);
        customer.RegisterDevice([9], DevicePlatform.Ios, "t", Now);
        customer.RequestDeletion(Now);

        customer.Anonymize(Now.AddDays(30)).ShouldBeTrue();
        customer.Anonymize(Now.AddDays(31)).ShouldBeFalse();

        var expected = "deleted:" + customer.Id.ToString().ToLowerInvariant();
        customer.PhoneE164.ShouldBe(expected);
        customer.PhoneE164.ShouldNotContain("1001234567");
        Customer.Tombstone(customer.Id).ShouldBe(expected);
        customer.FullName.ShouldBe("عميل محذوف");
        customer.Email.ShouldBeNull();
        customer.Status.ShouldBe(CustomerStatus.Deleted);
        customer.Addresses.ShouldBeEmpty();
        customer.Devices.ShouldBeEmpty();
        customer.DomainEvents.ShouldHaveSingleItem().ShouldBe(new CustomerAnonymized(customer.Id));

        customer.ClearDomainEvents();
        customer.DomainEvents.ShouldBeEmpty();
    }

    [Fact]
    public void Devices_AreUpsertedByHash_AndRegisterSetsOrClearsThePushToken()
    {
        var customer = New();

        var first = customer.TouchDevice([1, 2, 3], DevicePlatform.Android, Now);
        var again = customer.RegisterDevice([1, 2, 3], DevicePlatform.Web, " token ", Now.AddMinutes(5));

        again.ShouldBeSameAs(first);
        customer.Devices.ShouldHaveSingleItem();
        again.Platform.ShouldBe(DevicePlatform.Web);
        again.FcmToken.ShouldBe("token");
        again.LastSeenAt.ShouldBe(Now.AddMinutes(5));

        customer.TouchDevice([1, 2, 3], DevicePlatform.Web, Now.AddMinutes(6)).FcmToken.ShouldBe("token");
        customer.RegisterDevice([1, 2, 3], DevicePlatform.Web, null, Now.AddMinutes(7)).FcmToken.ShouldBeNull();
        customer.RegisterDevice([4], DevicePlatform.Ios, "x", Now);
        customer.Devices.Count.ShouldBe(2);
    }

    private static void Block(Customer customer) =>
        typeof(Customer).GetProperty(nameof(Customer.Status))!.SetValue(customer, CustomerStatus.Blocked);
}
