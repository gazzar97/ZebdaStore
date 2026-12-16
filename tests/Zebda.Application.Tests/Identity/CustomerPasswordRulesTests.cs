using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Zebda.Application.Abstractions;
using Zebda.Application.Identity;
using Zebda.Application.Identity.Abstractions;
using Zebda.Application.Identity.Auth;
using Zebda.Application.Identity.Profile;
using Zebda.Domain.Identity;
using DevicePlatform = Zebda.Application.Identity.Auth.DevicePlatform;

namespace Zebda.Application.Tests.Identity;

/// <summary>D-055: password normalisation, validators and the OTP-fresh window (AC 10, 13, 14).</summary>
public class CustomerPasswordRulesTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 16, 10, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("pass٢٠٢٦word", "pass2026word")]
    [InlineData("۰۱۲۳۴۵۶۷۸۹", "0123456789")]
    [InlineData("٠١٢٣٤٥٦٧٨٩", "0123456789")]
    [InlineData("pass2026word", "pass2026word")]
    [InlineData(" كلمة سر ", " كلمة سر ")]
    [InlineData("", "")]
    public void Normalize_ConvertsArabicDigitsOnly(string input, string expected) =>
        CustomerPassword.Normalize(input).ShouldBe(expected);

    [Fact]
    public void Normalize_KeepsSpacesAndCase_AndRejectsNull()
    {
        CustomerPassword.Normalize("  Pass ١ ").ShouldBe("  Pass 1 ");
        Should.Throw<ArgumentNullException>(() => CustomerPassword.Normalize(null!));
    }

    [Theory]
    [InlineData("١٢٣٤٥٦", "123456")]
    [InlineData("۱۲۳۴۵۶", "123456")]
    [InlineData(" 123456 ", "123456")]
    [InlineData("12345a", null)]
    [InlineData("1234567", null)]
    public void OtpCode_Normalize_IsUnchanged(string input, string? expected) =>
        OtpCode.Normalize(input).ShouldBe(expected);

    [Theory]
    [InlineData(7, false)]
    [InlineData(8, true)]
    [InlineData(128, true)]
    [InlineData(129, false)]
    public void SetMyPassword_NewPasswordLength(int length, bool valid)
    {
        var result = new SetMyPasswordRequestValidator().Validate(new SetMyPasswordRequest(new string('a', length)));

        result.IsValid.ShouldBe(valid);
        if (!valid)
        {
            var error = result.Errors.ShouldHaveSingleItem();
            error.PropertyName.ShouldBe("NewPassword");
            error.ErrorMessage.ShouldBe("كلمة المرور يجب أن تكون من 8 إلى 128 حرفاً");
        }
    }

    [Fact]
    public void SetMyPassword_NullNewPassword_IsInvalid() =>
        new SetMyPasswordRequestValidator().Validate(new SetMyPasswordRequest(null!)).IsValid.ShouldBeFalse();

    [Fact]
    public void SetMyPassword_CurrentPassword_NullOrUpTo128_IsValid_129IsNot()
    {
        var validator = new SetMyPasswordRequestValidator();

        validator.Validate(new SetMyPasswordRequest("12345678", null)).IsValid.ShouldBeTrue();
        validator.Validate(new SetMyPasswordRequest("12345678", string.Empty)).IsValid.ShouldBeTrue();
        validator.Validate(new SetMyPasswordRequest("12345678", new string('x', 128))).IsValid.ShouldBeTrue();
        var tooLong = validator.Validate(new SetMyPasswordRequest("12345678", new string('x', 129)));
        tooLong.Errors.ShouldHaveSingleItem().PropertyName.ShouldBe("CurrentPassword");
        tooLong.Errors.Single().ErrorMessage.ShouldBe("كلمة المرور طويلة جداً");
    }

    [Fact]
    public void PasswordLogin_Validator()
    {
        var validator = new PasswordLoginRequestValidator();

        validator.Validate(new PasswordLoginRequest("01001234567", "x", "d", DevicePlatform.Android)).IsValid.ShouldBeTrue();
        validator.Validate(new PasswordLoginRequest("01001234567", new string('x', 128), "d", DevicePlatform.Web)).IsValid.ShouldBeTrue();
        validator.Validate(new PasswordLoginRequest("0130", "", "", (DevicePlatform)42)).Errors.Select(e => e.PropertyName).Distinct()
            .ShouldBe(["Phone", "Password", "DeviceId", "Platform"], ignoreOrder: true);
        validator.Validate(new PasswordLoginRequest("01001234567", "", "d", DevicePlatform.Ios)).Errors.ShouldHaveSingleItem().ErrorMessage.ShouldBe("كلمة المرور مطلوبة");
        validator.Validate(new PasswordLoginRequest("01001234567", new string('x', 129), "d", DevicePlatform.Ios)).Errors.ShouldHaveSingleItem().ErrorMessage.ShouldBe("كلمة المرور طويلة جداً");
        validator.Validate(new PasswordLoginRequest("01001234567", "x", new string('d', 101), DevicePlatform.Ios)).Errors.ShouldHaveSingleItem().PropertyName.ShouldBe("DeviceId");
    }

    [Theory]
    [InlineData("01001234567", true)]
    [InlineData("+20 100 123 4567", true)]
    [InlineData("01301234567", false)]
    [InlineData("", false)]
    public void LoginOptions_Validator(string phone, bool valid) =>
        new LoginOptionsRequestValidator().Validate(new LoginOptionsRequest(phone)).IsValid.ShouldBe(valid);

    [Fact]
    public void OtpFresh_ExactlyTenMinutes_IsFresh_OneSecondMore_IsNot_FutureIsNot()
    {
        var window = TimeSpan.FromMinutes(10);

        SetMyPasswordHandler.IsOtpFresh(Now, Now, window).ShouldBeTrue();
        SetMyPasswordHandler.IsOtpFresh(Now - window, Now, window).ShouldBeTrue();
        SetMyPasswordHandler.IsOtpFresh(Now - window - TimeSpan.FromSeconds(1), Now, window).ShouldBeFalse();
        SetMyPasswordHandler.IsOtpFresh(Now + TimeSpan.FromSeconds(1), Now, window).ShouldBeFalse();
        SetMyPasswordHandler.IsOtpFresh(null, Now, window).ShouldBeFalse();
    }

    [Fact]
    public void CustomerPasswordOptions_Defaults()
    {
        var options = new CustomerPasswordOptions();

        options.MaxFailures.ShouldBe(5);
        options.LockoutMinutes.ShouldBe(15);
        options.OtpFreshMinutes.ShouldBe(10);
        CustomerPasswordOptions.SectionName.ShouldBe("Identity:CustomerPassword");
    }
}

/// <summary>Unit tests of <see cref="PasswordLoginHandler"/> and <see cref="SetMyPasswordHandler"/> (fakes; the DB behaviour is in the integration tests).</summary>
public class CustomerPasswordHandlerTests
{
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 16, 10, 0, 0, TimeSpan.Zero));
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly IUnitOfWorkTransaction _transaction = Substitute.For<IUnitOfWorkTransaction>();
    private readonly ICustomerRepository _customers = Substitute.For<ICustomerRepository>();
    private readonly IRefreshTokenRepository _tokens = Substitute.For<IRefreshTokenRepository>();
    private readonly IPasswordHasher _hasher = Substitute.For<IPasswordHasher>();
    private readonly IAccessTokenIssuer _issuer = Substitute.For<IAccessTokenIssuer>();
    private readonly IPhoneLock _phoneLock = Substitute.For<IPhoneLock>();
    private readonly Customer _customer;

    public CustomerPasswordHandlerTests()
    {
        _unitOfWork.BeginTransactionAsync(Arg.Any<CancellationToken>()).Returns(_transaction);
        _hasher.Hash(Arg.Any<string>()).Returns(c => "hash:" + c.Arg<string>());
        _hasher.Verify(Arg.Any<string>(), Arg.Any<string>()).Returns(c => c.ArgAt<string>(0) == "hash:" + c.ArgAt<string>(1) ? PasswordCheck.Success : PasswordCheck.Failed);
        _issuer.IssueCustomer(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CustomerSignInMethod?>()).Returns(new AccessToken("jwt", _time.GetUtcNow().AddMinutes(15)));
        _customer = Customer.Register(PhoneNumber.Parse("01001234567").Value, SignupChannel.App, _time.GetUtcNow());
        _customers.GetByPhoneWithDevicesForUpdateAsync("+201001234567", Arg.Any<CancellationToken>()).Returns(_customer);
        _customers.GetForUpdateAsync(_customer.Id, Arg.Any<CancellationToken>()).Returns(_customer);
    }

    private PasswordLoginHandler LoginHandler()
    {
        var tokenHasher = Substitute.For<ITokenHasher>();
        tokenHasher.Hash(Arg.Any<string>()).Returns([1, 2, 3]);
        var generator = Substitute.For<IRefreshTokenGenerator>();
        generator.Generate().Returns("refresh");
        var starter = new CustomerSessionStarter(_tokens, tokenHasher, generator, _issuer, Options.Create(new JwtOptions()));
        return new PasswordLoginHandler(
            _unitOfWork, _phoneLock, _customers, _hasher, new CustomerDummyPasswordHash(_hasher), starter, Options.Create(new CustomerPasswordOptions()), _time,
            NullLogger<PasswordLoginHandler>.Instance);
    }

    private SetMyPasswordHandler SetHandler() =>
        new(_unitOfWork, _customers, _tokens, _hasher, Options.Create(new CustomerPasswordOptions()), _time, NullLogger<SetMyPasswordHandler>.Instance);

    private static PasswordLoginRequest Login(string password, string phone = "01001234567") => new(phone, password, "device", DevicePlatform.Android);

    [Fact]
    public async Task Login_InvalidPhone_ReturnsTheFieldError_WithoutATransaction()
    {
        var result = await LoginHandler().HandleAsync(Login("x", "0130"), CancellationToken.None);

        result.Error.Code.ShouldBe(IdentityErrors.ValidationFailedCode);
        await _unitOfWork.DidNotReceive().BeginTransactionAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Login_UnknownPhoneOrNoPassword_VerifiesTheDummyHash_AndReturnsInvalidCredentials()
    {
        (await LoginHandler().HandleAsync(Login("whatever"), CancellationToken.None)).Error.ShouldBe(IdentityErrors.InvalidCredentials);
        (await LoginHandler().HandleAsync(Login("whatever", "01101234567"), CancellationToken.None)).Error.ShouldBe(IdentityErrors.InvalidCredentials);

        _hasher.Received(2).Verify("hash:zebda-dummy-customer-password-for-timing", "whatever");
        await _phoneLock.Received(1).LockAsync("+201001234567", Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Login_RehashNeeded_ReplacesTheHash_KeepsPasswordSetAt_AndIssuesAPasswordToken()
    {
        _customer.SetPassword("old-format", _time.GetUtcNow());
        _hasher.Verify("old-format", "secret-pass").Returns(PasswordCheck.SuccessRehashNeeded);
        _time.Advance(TimeSpan.FromDays(1));

        var result = await LoginHandler().HandleAsync(Login("secret-pass"), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Customer.PasswordSet.ShouldBeTrue();
        result.Value.Customer.IsNew.ShouldBeFalse();
        _customer.PasswordHash.ShouldBe("hash:secret-pass");
        _customer.PasswordSetAt.ShouldBe(_time.GetUtcNow().AddDays(-1));
        _issuer.Received(1).IssueCustomer(_customer.Id, Arg.Any<Guid>(), CustomerSignInMethod.Password);
        await _transaction.Received(1).CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Login_ArabicDigits_AreComparedAsAscii()
    {
        _customer.SetPassword("hash:pass2026word", _time.GetUtcNow());

        (await LoginHandler().HandleAsync(Login("pass٢٠٢٦word"), CancellationToken.None)).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task Login_Blocked_WithTheCorrectPassword_ReturnsBlocked_AndSavesNothing()
    {
        _customer.SetPassword("hash:right-pass", _time.GetUtcNow());
        typeof(Customer).GetProperty(nameof(Customer.Status))!.SetValue(_customer, CustomerStatus.Blocked);

        (await LoginHandler().HandleAsync(Login("right-pass"), CancellationToken.None)).Error.ShouldBe(IdentityErrors.CustomerBlocked);

        _tokens.DidNotReceive().Add(Arg.Any<RefreshToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SetPassword_UnknownCustomer_ReturnsNotFound()
    {
        var result = await SetHandler().HandleAsync(new SetMyPasswordCommand(Guid.CreateVersion7(), Guid.CreateVersion7(), null, new SetMyPasswordRequest("12345678")), CancellationToken.None);

        result.Error.ShouldBe(IdentityErrors.NotFound);
    }

    [Fact]
    public async Task SetPassword_First_IgnoresCurrent_HashesNormalized_AndRevokesOthers()
    {
        var session = Guid.CreateVersion7();

        var result = await SetHandler().HandleAsync(new SetMyPasswordCommand(_customer.Id, session, null, new SetMyPasswordRequest("new-pass-٩", "ignored")), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        _customer.PasswordHash.ShouldBe("hash:new-pass-9");
        _customer.PasswordSetAt.ShouldBe(_time.GetUtcNow());
        await _tokens.Received(1).RevokeOthersAsync(_customer.Id, session, _time.GetUtcNow(), Arg.Any<CancellationToken>());
        await _transaction.Received(1).CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SetPassword_Change_Required_Missing_Locked_Wrong_Right()
    {
        _customer.SetPassword("hash:current-pass", _time.GetUtcNow());
        var session = Guid.CreateVersion7();
        SetMyPasswordCommand Command(string? current) => new(_customer.Id, session, null, new SetMyPasswordRequest("next-pass-1", current));

        (await SetHandler().HandleAsync(Command(null), CancellationToken.None)).Error.ShouldBe(IdentityErrors.CurrentPasswordRequired);
        (await SetHandler().HandleAsync(Command(string.Empty), CancellationToken.None)).Error.ShouldBe(IdentityErrors.CurrentPasswordRequired);
        _customer.FailedLoginCount.ShouldBe(0);

        for (var i = 0; i < 4; i++)
        {
            (await SetHandler().HandleAsync(Command("wrong"), CancellationToken.None)).Error.ShouldBe(IdentityErrors.CurrentPasswordInvalid);
        }

        _customer.FailedLoginCount.ShouldBe(4);
        var locked = await SetHandler().HandleAsync(Command("wrong"), CancellationToken.None);
        locked.Error.Code.ShouldBe(IdentityErrors.CustomerLockedOutCode);
        locked.Error.RetryAfter.ShouldBe(TimeSpan.FromMinutes(15));

        _time.Advance(TimeSpan.FromMinutes(5));
        var stillLocked = await SetHandler().HandleAsync(Command("current-pass"), CancellationToken.None);
        stillLocked.Error.Code.ShouldBe(IdentityErrors.CustomerLockedOutCode);
        stillLocked.Error.RetryAfter.ShouldBe(TimeSpan.FromMinutes(10));

        _time.Advance(TimeSpan.FromMinutes(10));
        (await SetHandler().HandleAsync(Command("current-pass"), CancellationToken.None)).IsSuccess.ShouldBeTrue();
        _customer.PasswordHash.ShouldBe("hash:next-pass-1");
        _customer.LockoutUntil.ShouldBeNull();
    }

    [Fact]
    public async Task SetPassword_OtpFresh_DoesNotNeedTheCurrentPassword()
    {
        _customer.SetPassword("hash:current-pass", _time.GetUtcNow());
        var otpAt = _time.GetUtcNow();
        _time.Advance(TimeSpan.FromMinutes(10));

        var result = await SetHandler().HandleAsync(new SetMyPasswordCommand(_customer.Id, Guid.CreateVersion7(), otpAt, new SetMyPasswordRequest("reset-pass-1")), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        _customer.PasswordHash.ShouldBe("hash:reset-pass-1");
    }
}

public class GetLoginOptionsHandlerTests
{
    [Fact]
    public async Task InvalidPhone_ReturnsTheFieldError_WithoutAQuery()
    {
        var customers = Substitute.For<ICustomerRepository>();

        var result = await new GetLoginOptionsHandler(customers).HandleAsync(new LoginOptionsRequest("0130"), CancellationToken.None);

        result.Error.Code.ShouldBe(IdentityErrors.ValidationFailedCode);
        await customers.DidNotReceive().HasPasswordByPhoneAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ValidPhone_AsksByE164()
    {
        var customers = Substitute.For<ICustomerRepository>();
        customers.HasPasswordByPhoneAsync("+201001234567", Arg.Any<CancellationToken>()).Returns(true);

        var result = await new GetLoginOptionsHandler(customers).HandleAsync(new LoginOptionsRequest("٠١٠٠١٢٣٤٥٦٧"), CancellationToken.None);

        result.Value.PasswordSet.ShouldBeTrue();
    }
}

/// <summary>Rework R1: the dummy hash is computed once per process (singleton), and whitespace-only passwords are usable.</summary>
public class CustomerPasswordReworkTests
{
    [Fact]
    public void DummyHash_IsComputedOnce()
    {
        var hasher = Substitute.For<IPasswordHasher>();
        hasher.Hash(Arg.Any<string>()).Returns("dummy-hash");
        var dummy = new CustomerDummyPasswordHash(hasher);

        dummy.Value.ShouldBe("dummy-hash");
        dummy.Value.ShouldBe("dummy-hash");

        hasher.Received(1).Hash(Arg.Any<string>());
    }

    [Fact]
    public void DummyHash_IsRegisteredAsASingleton()
    {
        var services = new Microsoft.Extensions.DependencyInjection.ServiceCollection();
        Zebda.Application.DependencyInjection.AddApplication(services);

        services.Single(d => d.ServiceType == typeof(CustomerDummyPasswordHash)).Lifetime
            .ShouldBe(Microsoft.Extensions.DependencyInjection.ServiceLifetime.Singleton);
    }

    [Theory]
    [InlineData(" ", true)]
    [InlineData("        ", true)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void PasswordLogin_WhitespaceOnlyPassword_IsAccepted(string? password, bool valid) =>
        new PasswordLoginRequestValidator().Validate(new PasswordLoginRequest("01001234567", password!, "d", DevicePlatform.Android)).IsValid.ShouldBe(valid);

    [Fact]
    public void SetMyPassword_WhitespaceOnlyNewPassword_IsAccepted() =>
        new SetMyPasswordRequestValidator().Validate(new SetMyPasswordRequest("        ")).IsValid.ShouldBeTrue();
}
