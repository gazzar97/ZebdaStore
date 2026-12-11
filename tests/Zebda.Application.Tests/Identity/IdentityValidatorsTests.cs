using Zebda.Application.Identity.Admin;
using Zebda.Application.Identity.Auth;
using Zebda.Application.Identity.Profile;

namespace Zebda.Application.Tests.Identity;

public class IdentityValidatorsTests
{
    private static string[] Errors<T>(FluentValidation.IValidator<T> validator, T value) =>
        validator.Validate(value).Errors.Select(e => e.PropertyName).Distinct().ToArray();

    [Theory]
    [InlineData("01001234567", true)]
    [InlineData("٠١٠٠١٢٣٤٥٦٧", true)]
    [InlineData("01301234567", false)]
    [InlineData("", false)]
    public void RequestOtp_ValidatesThePhone(string phone, bool valid)
    {
        var result = new RequestOtpRequestValidator().Validate(new RequestOtpRequest(phone));

        result.IsValid.ShouldBe(valid);
        if (!valid)
        {
            result.Errors.ShouldAllBe(e => e.PropertyName == "Phone");
        }
    }

    [Fact]
    public void VerifyOtp_RequiresChallengeSixDigitCodeAndDevice()
    {
        Errors(new VerifyOtpRequestValidator(), new VerifyOtpRequest(Guid.Empty, "12", "", (DevicePlatform)99))
            .ShouldBe(["ChallengeId", "Code", "DeviceId", "Platform"], ignoreOrder: true);
        new VerifyOtpRequestValidator().Validate(new VerifyOtpRequest(Guid.CreateVersion7(), "١٢٣٤٥٦", "d", DevicePlatform.Ios)).IsValid.ShouldBeTrue();
    }

    [Fact]
    public void RefreshToken_RequiresTokenAndDevice() =>
        Errors(new RefreshTokenRequestValidator(), new RefreshTokenRequest("", "")).ShouldBe(["RefreshToken", "DeviceId"], ignoreOrder: true);

    [Theory]
    [InlineData("أحمد علي", null, true)]
    [InlineData("  أحمد   علي ", "a@b.co", true)]
    [InlineData("أ", null, false)]
    [InlineData("   أ   ", null, false)]
    [InlineData("أحمد", "not-email", false)]
    [InlineData("أحمد", "", true)]
    public void UpdateMe(string name, string? email, bool valid) =>
        new UpdateMeRequestValidator().Validate(new UpdateMeRequest(name, email)).IsValid.ShouldBe(valid);

    [Fact]
    public void UpdateMe_RejectsNamesLongerThan100AfterNormalisation()
    {
        new UpdateMeRequestValidator().Validate(new UpdateMeRequest(new string('ب', 100))).IsValid.ShouldBeTrue();
        new UpdateMeRequestValidator().Validate(new UpdateMeRequest(new string('ب', 101))).IsValid.ShouldBeFalse();
    }

    [Fact]
    public void Address_RequiresFieldsLengthsAndBothCoordinates()
    {
        var validator = new AddressRequestValidator();

        validator.Validate(new AddressRequest("البيت", "القاهرة", "المعادي", "شارع 9", Latitude: 30m, Longitude: 31m)).IsValid.ShouldBeTrue();
        Errors(validator, new AddressRequest("", "", "", "")).ShouldBe(["Label", "Governorate", "CityArea", "Street"], ignoreOrder: true);
        Errors(validator, new AddressRequest(new string('x', 51), "ق", "م", "ش", Landmark: new string('x', 201))).ShouldBe(["Label", "Landmark"], ignoreOrder: true);
        Errors(validator, new AddressRequest("ب", "ق", "م", "ش", Latitude: 30m)).ShouldBe(["Longitude"]);
        Errors(validator, new AddressRequest("ب", "ق", "م", "ش", Longitude: 30m)).ShouldBe(["Latitude"]);
        Errors(validator, new AddressRequest("ب", "ق", "م", "ش", Latitude: 91m, Longitude: 181m)).ShouldBe(["Latitude", "Longitude"], ignoreOrder: true);
    }

    [Fact]
    public void RegisterDevice_RequiresDeviceAndKnownPlatform()
    {
        Errors(new RegisterDeviceRequestValidator(), new RegisterDeviceRequest("", (DevicePlatform)42)).ShouldBe(["DeviceId", "Platform"], ignoreOrder: true);
        new RegisterDeviceRequestValidator().Validate(new RegisterDeviceRequest("d", DevicePlatform.Web, null)).IsValid.ShouldBeTrue();
    }

    [Fact]
    // No e-mail format check: a malformed e-mail is just an unknown one (401, docs/06 §3.1).
    public void AdminLogin_RequiresEmailAndPassword() =>
        Errors(new AdminLoginRequestValidator(), new AdminLoginRequest("", "")).ShouldBe(["Email", "Password"], ignoreOrder: true);

    [Fact]
    public void ChangePassword_EnforcesLengthAndDifference()
    {
        var validator = new ChangePasswordRequestValidator();

        validator.Validate(new ChangePasswordRequest("Old-Password-1", "New-Password-12")).IsValid.ShouldBeTrue();
        Errors(validator, new ChangePasswordRequest("Old-Password-1", "Short-1234!")).ShouldBe(["NewPassword"]);
        Errors(validator, new ChangePasswordRequest("Same-Password-1", "Same-Password-1")).ShouldBe(["NewPassword"]);
        Errors(validator, new ChangePasswordRequest("", new string('a', 129))).ShouldBe(["CurrentPassword", "NewPassword"], ignoreOrder: true);
    }

    [Fact]
    public void AdminUsers_ValidateEmailNameAndRoles()
    {
        new CreateAdminUserRequestValidator().Validate(new CreateAdminUserRequest("a@zebda.test", "موظف", [Guid.CreateVersion7()])).IsValid.ShouldBeTrue();
        Errors(new CreateAdminUserRequestValidator(), new CreateAdminUserRequest("bad", "م", null!)).ShouldBe(["Email", "FullName", "RoleIds"], ignoreOrder: true);
        Errors(new UpdateAdminUserRequestValidator(), new UpdateAdminUserRequest("", null!, true)).ShouldBe(["FullName", "RoleIds"], ignoreOrder: true);
    }

    [Fact]
    public void Role_ValidatesNameAndKnownPermissions()
    {
        new RoleRequestValidator().Validate(new RoleRequest("Support", ["orders.read"], "خدمة")).IsValid.ShouldBeTrue();
        Errors(new RoleRequestValidator(), new RoleRequest("", ["orders.read"])).ShouldBe(["Name"]);
        new RoleRequestValidator().Validate(new RoleRequest("Support", ["nope"])).IsValid.ShouldBeFalse();
    }

    [Fact]
    public void ListAdminUsers_BoundsPaging()
    {
        new ListAdminUsersQueryValidator().Validate(new ListAdminUsersQuery()).IsValid.ShouldBeTrue();
        Errors(new ListAdminUsersQueryValidator(), new ListAdminUsersQuery(Page: 0, PageSize: 101)).ShouldBe(["Page", "PageSize"], ignoreOrder: true);
    }
}
