using Zebda.Domain.Identity;

namespace Zebda.Domain.Tests.Identity;

/// <summary>AC 12 domain rules: default handling, limit, ownership.</summary>
public class CustomerAddressRulesTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 10, 0, 0, TimeSpan.Zero);

    private static Customer New() => Customer.Register(PhoneNumber.Parse("01001234567").Value, SignupChannel.App, Now);

    private static AddressDetails Details(string label) =>
        AddressDetails.Create($" {label} ", "القاهرة", "مدينة نصر", "عباس العقاد", " 12 ", "  ", null, " بجوار البنك ", 30.1m, 31.2m);

    [Fact]
    public void Create_TrimsAndNullsOptionalText()
    {
        var details = Details("البيت");

        details.Label.ShouldBe("البيت");
        details.Building.ShouldBe("12");
        details.Floor.ShouldBeNull();
        details.Apartment.ShouldBeNull();
        details.Landmark.ShouldBe("بجوار البنك");
        details.Latitude.ShouldBe(30.1m);
        AddressDetails.Optional("  ").ShouldBeNull();
    }

    [Fact]
    public void FirstAddress_BecomesDefault_AndANewDefaultMovesIt()
    {
        var customer = New();

        var home = customer.AddAddress(Details("البيت"), makeDefault: false, Now).Value;
        var work = customer.AddAddress(Details("الشغل"), makeDefault: false, Now.AddMinutes(1)).Value;
        home.IsDefault.ShouldBeTrue();
        work.IsDefault.ShouldBeFalse();

        var other = customer.AddAddress(Details("العيلة"), makeDefault: true, Now.AddMinutes(2)).Value;

        other.IsDefault.ShouldBeTrue();
        home.IsDefault.ShouldBeFalse();
        customer.DefaultAddress.ShouldBe(other);
        home.CustomerId.ShouldBe(customer.Id);
    }

    [Fact]
    public void Update_FalseOnTheDefaultIsIgnored_TrueMovesTheDefault()
    {
        var customer = New();
        var home = customer.AddAddress(Details("البيت"), false, Now).Value;
        var work = customer.AddAddress(Details("الشغل"), false, Now).Value;

        customer.UpdateAddress(home.Id, Details("المنزل"), makeDefault: false, Now.AddMinutes(1)).Value.IsDefault.ShouldBeTrue();
        home.Label.ShouldBe("المنزل");
        home.UpdatedAt.ShouldBe(Now.AddMinutes(1));

        customer.UpdateAddress(work.Id, Details("الشغل"), makeDefault: true, Now.AddMinutes(2));

        work.IsDefault.ShouldBeTrue();
        home.IsDefault.ShouldBeFalse();
    }

    [Fact]
    public void Remove_TheDefaultPromotesTheMostRecentlyCreated()
    {
        var customer = New();
        var first = customer.AddAddress(Details("1"), false, Now).Value;
        var second = customer.AddAddress(Details("2"), false, Now.AddMinutes(1)).Value;
        var third = customer.AddAddress(Details("3"), false, Now.AddMinutes(2)).Value;

        customer.RemoveAddress(first.Id, Now.AddMinutes(3)).IsSuccess.ShouldBeTrue();

        third.IsDefault.ShouldBeTrue();
        second.IsDefault.ShouldBeFalse();
        customer.RemoveAddress(second.Id, Now).IsSuccess.ShouldBeTrue();
        third.IsDefault.ShouldBeTrue();
        customer.RemoveAddress(third.Id, Now).IsSuccess.ShouldBeTrue();
        customer.Addresses.ShouldBeEmpty();
        customer.DefaultAddress.ShouldBeNull();
    }

    [Fact]
    public void UnknownAddress_IsNotFound()
    {
        var customer = New();

        customer.UpdateAddress(Guid.CreateVersion7(), Details("x"), false, Now).Error.ShouldBe(IdentityErrors.NotFound);
        customer.RemoveAddress(Guid.CreateVersion7(), Now).Error.ShouldBe(IdentityErrors.NotFound);
    }

    [Fact]
    public void TwentyFirstAddress_IsRefused()
    {
        var customer = New();
        for (var i = 0; i < Customer.MaxAddresses; i++)
        {
            customer.AddAddress(Details($"{i}"), false, Now).IsSuccess.ShouldBeTrue();
        }

        customer.AddAddress(Details("21"), true, Now).Error.ShouldBe(IdentityErrors.AddressLimitReached);
        customer.Addresses.Count.ShouldBe(20);
    }
}
