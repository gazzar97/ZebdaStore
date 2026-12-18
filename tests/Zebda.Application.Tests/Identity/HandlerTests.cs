using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Zebda.Application.Abstractions;
using Zebda.Application.Identity;
using Zebda.Application.Identity.Abstractions;
using Zebda.Application.Identity.Admin;
using Zebda.Application.Identity.Auth;
using Zebda.Application.Identity.Contracts;
using Zebda.Domain.Identity;

namespace Zebda.Application.Tests.Identity;

public class AdminLoginHandlerTests
{
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 10, 10, 0, 0, TimeSpan.Zero));
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly IUnitOfWorkTransaction _transaction = Substitute.For<IUnitOfWorkTransaction>();
    private readonly IAdminUserRepository _admins = Substitute.For<IAdminUserRepository>();
    private readonly IAdminRoleRepository _roles = Substitute.For<IAdminRoleRepository>();
    private readonly IAdminRefreshTokenRepository _tokens = Substitute.For<IAdminRefreshTokenRepository>();
    private readonly IPasswordHasher _hasher = Substitute.For<IPasswordHasher>();
    private readonly IAccessTokenIssuer _issuer = Substitute.For<IAccessTokenIssuer>();

    public AdminLoginHandlerTests()
    {
        _unitOfWork.BeginTransactionAsync(Arg.Any<CancellationToken>()).Returns(_transaction);
        _hasher.Hash(Arg.Any<string>()).Returns(c => "hash:" + c.Arg<string>());
        _hasher.Verify(Arg.Any<string>(), Arg.Any<string>()).Returns(c => c.ArgAt<string>(0) == "hash:" + c.ArgAt<string>(1) ? PasswordCheck.Success : PasswordCheck.Failed);
        _issuer.IssueAdmin(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<string>>()).Returns(new AccessToken("jwt", _time.GetUtcNow().AddMinutes(15)));
        _roles.GetByIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([]);
        _admins.GetPermissionsAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(["catalog.read"]);
    }

    private AdminLoginHandler Handler()
    {
        var tokenHasher = Substitute.For<ITokenHasher>();
        tokenHasher.Hash(Arg.Any<string>()).Returns([1, 2, 3]);
        var generator = Substitute.For<IRefreshTokenGenerator>();
        generator.Generate().Returns("refresh");
        return new AdminLoginHandler(
            _unitOfWork, _admins, _roles, _tokens, _hasher, tokenHasher, generator, _issuer,
            Options.Create(new AdminLockoutOptions()), Options.Create(new JwtOptions()), _time, NullLogger<AdminLoginHandler>.Instance);
    }

    private AdminUser Admin(bool active = true)
    {
        var admin = AdminUser.Create("a@zebda.test", "مدير", "hash:Correct-Password-1", mustChangePassword: false, _time.GetUtcNow());
        if (!active)
        {
            admin.Deactivate(_time.GetUtcNow());
        }

        _admins.GetByEmailAsync("a@zebda.test", true, Arg.Any<CancellationToken>()).Returns(admin);
        return admin;
    }

    [Fact]
    public async Task UnknownEmail_StillVerifiesAHash_AndReturnsInvalidCredentials()
    {
        var result = await Handler().HandleAsync(new AdminLoginRequest("Nobody@Zebda.Test", "x"), CancellationToken.None);

        result.Error.ShouldBe(IdentityErrors.AdminInvalidCredentials);
        _hasher.Received(1).Verify(Arg.Any<string>(), "x");
    }

    [Fact]
    public async Task LockedOutAdmin_IsRefusedBeforeThePasswordIsChecked()
    {
        var admin = Admin();
        for (var i = 0; i < 5; i++)
        {
            admin.RecordFailedLogin(_time.GetUtcNow(), 5, TimeSpan.FromMinutes(15));
        }

        _time.Advance(TimeSpan.FromMinutes(5));
        var result = await Handler().HandleAsync(new AdminLoginRequest("a@zebda.test", "Correct-Password-1"), CancellationToken.None);

        result.Error.Code.ShouldBe("admin.locked_out");
        result.Error.RetryAfter.ShouldBe(TimeSpan.FromMinutes(10));
        _hasher.DidNotReceive().Verify(Arg.Any<string>(), Arg.Any<string>());
    }

    [Fact]
    public async Task FifthWrongPassword_LocksAndCommits()
    {
        var admin = Admin();
        for (var i = 0; i < 4; i++)
        {
            (await Handler().HandleAsync(new AdminLoginRequest("a@zebda.test", "wrong"), CancellationToken.None)).Error.ShouldBe(IdentityErrors.AdminInvalidCredentials);
        }

        var fifth = await Handler().HandleAsync(new AdminLoginRequest("a@zebda.test", "wrong"), CancellationToken.None);

        fifth.Error.Code.ShouldBe("admin.locked_out");
        fifth.Error.RetryAfter.ShouldBe(TimeSpan.FromMinutes(15));
        admin.LockoutUntil.ShouldBe(_time.GetUtcNow().AddMinutes(15));
        await _transaction.Received(5).CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task InactiveAdmin_WithTheRightPassword_GetsTheGenericError_AndNoSession()
    {
        Admin(active: false);

        var result = await Handler().HandleAsync(new AdminLoginRequest("a@zebda.test", "Correct-Password-1"), CancellationToken.None);

        result.Error.ShouldBe(IdentityErrors.AdminInvalidCredentials);
        _tokens.DidNotReceive().Add(Arg.Any<AdminRefreshToken>());
    }

    [Fact]
    public async Task InactiveAdmin_WithAWrongPassword_IsNotLockedOut()
    {
        var admin = Admin(active: false);

        (await Handler().HandleAsync(new AdminLoginRequest("a@zebda.test", "wrong"), CancellationToken.None)).Error.ShouldBe(IdentityErrors.AdminInvalidCredentials);

        admin.FailedLoginCount.ShouldBe(0);
    }

    [Fact]
    public async Task Success_StartsASession_RehashesWhenNeeded_AndResetsCounters()
    {
        var admin = Admin();
        admin.RecordFailedLogin(_time.GetUtcNow(), 5, TimeSpan.FromMinutes(15));
        _hasher.Verify("hash:Correct-Password-1", "Correct-Password-1").Returns(PasswordCheck.SuccessRehashNeeded);
        AdminRefreshToken? stored = null;
        _tokens.Add(Arg.Do<AdminRefreshToken>(t => stored = t));

        var result = await Handler().HandleAsync(new AdminLoginRequest("A@Zebda.Test", "Correct-Password-1"), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.RefreshToken.ShouldBe("refresh");
        result.Value.Admin.Permissions.ShouldBe(["catalog.read"]);
        admin.FailedLoginCount.ShouldBe(0);
        admin.LastLoginAt.ShouldBe(_time.GetUtcNow());
        _hasher.Received(1).Hash("Correct-Password-1");
        stored.ShouldNotBeNull();
        stored.ExpiresAt.ShouldBe(_time.GetUtcNow().AddMinutes(30));
        stored.SessionExpiresAt.ShouldBe(_time.GetUtcNow().AddHours(12));
        _issuer.Received(1).IssueAdmin(admin.Id, stored.FamilyId, Arg.Any<IReadOnlyCollection<string>>());
    }
}

public class RefreshCustomerTokenHandlerTests
{
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 10, 10, 0, 0, TimeSpan.Zero));
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly IUnitOfWorkTransaction _transaction = Substitute.For<IUnitOfWorkTransaction>();
    private readonly IRefreshTokenRepository _tokens = Substitute.For<IRefreshTokenRepository>();
    private readonly ICustomerRepository _customers = Substitute.For<ICustomerRepository>();
    private readonly Customer _customer;

    public RefreshCustomerTokenHandlerTests()
    {
        _unitOfWork.BeginTransactionAsync(Arg.Any<CancellationToken>()).Returns(_transaction);
        _customer = Customer.Register(PhoneNumber.Parse("01001234567").Value, SignupChannel.App, _time.GetUtcNow());
        _customers.GetByIdAsync(_customer.Id, Arg.Any<CancellationToken>()).Returns(_customer);
    }

    private RefreshCustomerTokenHandler Handler()
    {
        var hasher = Substitute.For<ITokenHasher>();
        hasher.Hash(Arg.Any<string>()).Returns(c => System.Text.Encoding.UTF8.GetBytes(c.Arg<string>()));
        var generator = Substitute.For<IRefreshTokenGenerator>();
        generator.Generate().Returns("next");
        var issuer = Substitute.For<IAccessTokenIssuer>();
        issuer.IssueCustomer(Arg.Any<Guid>(), Arg.Any<Guid>()).Returns(new AccessToken("jwt", _time.GetUtcNow().AddMinutes(15)));
        return new RefreshCustomerTokenHandler(_unitOfWork, _tokens, _customers, hasher, generator, issuer, Options.Create(new JwtOptions()), _time, NullLogger<RefreshCustomerTokenHandler>.Instance);
    }

    private RefreshToken Stored(string value)
    {
        var token = RefreshToken.Issue(_customer.Id, Guid.CreateVersion7(), System.Text.Encoding.UTF8.GetBytes(value), "device", _time.GetUtcNow(), TimeSpan.FromDays(30));
        _tokens.GetByHashForUpdateAsync(Arg.Is<byte[]>(b => b.SequenceEqual(token.TokenHash)), Arg.Any<CancellationToken>()).Returns(token);
        return token;
    }

    [Fact]
    public async Task ValidToken_Rotates()
    {
        var token = Stored("current");

        var result = await Handler().HandleAsync(new RefreshTokenRequest("current", "device"), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.RefreshToken.ShouldBe("next");
        result.Value.Customer.IsNew.ShouldBeFalse();
        token.WasRotated.ShouldBeTrue();
        _tokens.Received(1).Add(Arg.Is<RefreshToken>(t => t.FamilyId == token.FamilyId && t.ExpiresAt == _time.GetUtcNow().AddDays(30)));
    }

    [Fact]
    public async Task RotatedTokenPresentedAgain_RevokesTheFamily()
    {
        var token = Stored("old");
        token.Rotate([9], _time.GetUtcNow(), TimeSpan.FromDays(30));

        var result = await Handler().HandleAsync(new RefreshTokenRequest("old", "device"), CancellationToken.None);

        result.Error.ShouldBe(IdentityErrors.RefreshInvalid);
        await _tokens.Received(1).RevokeFamilyAsync(_customer.Id, token.FamilyId, _time.GetUtcNow(), Arg.Any<CancellationToken>());
        await _transaction.Received(1).CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UnknownExpiredOrOtherDevice_AreInvalid_WithoutRevocation()
    {
        Stored("current");

        (await Handler().HandleAsync(new RefreshTokenRequest("unknown", "device"), CancellationToken.None)).Error.ShouldBe(IdentityErrors.RefreshInvalid);
        (await Handler().HandleAsync(new RefreshTokenRequest("current", "other"), CancellationToken.None)).Error.ShouldBe(IdentityErrors.RefreshInvalid);
        _time.Advance(TimeSpan.FromDays(30));
        (await Handler().HandleAsync(new RefreshTokenRequest("current", "device"), CancellationToken.None)).Error.ShouldBe(IdentityErrors.RefreshInvalid);

        await _tokens.DidNotReceive().RevokeFamilyAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task BlockedOrDeletedCustomer_IsRefused_AndTheFamilyRevoked()
    {
        var token = Stored("current");
        typeof(Customer).GetProperty(nameof(Customer.Status))!.SetValue(_customer, CustomerStatus.Blocked);

        (await Handler().HandleAsync(new RefreshTokenRequest("current", "device"), CancellationToken.None)).Error.ShouldBe(IdentityErrors.CustomerBlocked);

        typeof(Customer).GetProperty(nameof(Customer.Status))!.SetValue(_customer, CustomerStatus.PendingDeletion);
        (await Handler().HandleAsync(new RefreshTokenRequest("current", "device"), CancellationToken.None)).Error.ShouldBe(IdentityErrors.RefreshInvalid);
        await _tokens.Received(2).RevokeFamilyAsync(_customer.Id, token.FamilyId, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
    }
}

public class LogoutHandlerTests
{
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 18, 10, 0, 0, TimeSpan.Zero));
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly IUnitOfWorkTransaction _transaction = Substitute.For<IUnitOfWorkTransaction>();
    private readonly IRefreshTokenRepository _tokens = Substitute.For<IRefreshTokenRepository>();
    private readonly ICustomerRepository _customers = Substitute.For<ICustomerRepository>();
    private readonly ITokenHasher _hasher = Substitute.For<ITokenHasher>();
    private readonly Guid _customerId = Guid.CreateVersion7();
    private readonly Guid _sessionId = Guid.CreateVersion7();

    public LogoutHandlerTests()
    {
        _unitOfWork.BeginTransactionAsync(Arg.Any<CancellationToken>()).Returns(_transaction);
        _hasher.Hash(Arg.Any<string>()).Returns(c => System.Text.Encoding.UTF8.GetBytes("hash:" + c.Arg<string>()));
    }

    private LogoutHandler Handler() => new(_unitOfWork, _tokens, _customers, _hasher, _time);

    [Fact]
    public async Task RevokesTheFamily_AndClearsThePushTokenOfItsDevice_InOneTransaction()
    {
        _tokens.GetFamilyDeviceIdAsync(_customerId, _sessionId, Arg.Any<CancellationToken>()).Returns("device-a");

        var result = await Handler().HandleAsync(new LogoutCommand(_customerId, _sessionId), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        Received.InOrder(() =>
        {
            _unitOfWork.BeginTransactionAsync(Arg.Any<CancellationToken>());
            _tokens.RevokeFamilyAsync(_customerId, _sessionId, _time.GetUtcNow(), Arg.Any<CancellationToken>());
            _customers.ClearFcmTokenOfDeviceAsync(
                _customerId, Arg.Is<byte[]>(h => h.SequenceEqual(System.Text.Encoding.UTF8.GetBytes("hash:device-a"))), Arg.Any<CancellationToken>());
            _transaction.CommitAsync(Arg.Any<CancellationToken>());
        });
        await _customers.Received(1).ClearFcmTokenOfDeviceAsync(Arg.Any<Guid>(), Arg.Any<byte[]>(), Arg.Any<CancellationToken>());
        await _customers.DidNotReceive().ClearFcmTokenOfOtherCustomersAsync(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UnknownFamily_StillSucceeds_WithoutTouchingDevices()
    {
        _tokens.GetFamilyDeviceIdAsync(_customerId, _sessionId, Arg.Any<CancellationToken>()).Returns((string?)null);

        var result = await Handler().HandleAsync(new LogoutCommand(_customerId, _sessionId), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        await _tokens.Received(1).RevokeFamilyAsync(_customerId, _sessionId, _time.GetUtcNow(), Arg.Any<CancellationToken>());
        await _customers.DidNotReceive().ClearFcmTokenOfDeviceAsync(Arg.Any<Guid>(), Arg.Any<byte[]>(), Arg.Any<CancellationToken>());
        await _transaction.Received(1).CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RepeatedLogout_IsIdempotent()
    {
        _tokens.GetFamilyDeviceIdAsync(_customerId, _sessionId, Arg.Any<CancellationToken>()).Returns("device-a");

        (await Handler().HandleAsync(new LogoutCommand(_customerId, _sessionId), CancellationToken.None)).IsSuccess.ShouldBeTrue();
        (await Handler().HandleAsync(new LogoutCommand(_customerId, _sessionId), CancellationToken.None)).IsSuccess.ShouldBeTrue();

        await _customers.Received(2).ClearFcmTokenOfDeviceAsync(_customerId, Arg.Any<byte[]>(), Arg.Any<CancellationToken>());
        await _transaction.Received(2).CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task FailedClear_DoesNotCommit_SoTheRevokeRollsBack()
    {
        _tokens.GetFamilyDeviceIdAsync(_customerId, _sessionId, Arg.Any<CancellationToken>()).Returns("device-a");
        _customers.ClearFcmTokenOfDeviceAsync(Arg.Any<Guid>(), Arg.Any<byte[]>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new InvalidOperationException("db down")));

        await Should.ThrowAsync<InvalidOperationException>(() => Handler().HandleAsync(new LogoutCommand(_customerId, _sessionId), CancellationToken.None));

        await _transaction.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
        await _transaction.Received(1).DisposeAsync();
    }
}

public class UpdateAdminUserHandlerTests
{
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 10, 10, 0, 0, TimeSpan.Zero));
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly IUnitOfWorkTransaction _transaction = Substitute.For<IUnitOfWorkTransaction>();
    private readonly IAdminUserRepository _admins = Substitute.For<IAdminUserRepository>();
    private readonly IAdminRoleRepository _roles = Substitute.For<IAdminRoleRepository>();
    private readonly IAdminRefreshTokenRepository _tokens = Substitute.For<IAdminRefreshTokenRepository>();
    private readonly AdminUser _admin;
    private readonly AdminRole _role;

    public UpdateAdminUserHandlerTests()
    {
        _unitOfWork.BeginTransactionAsync(Arg.Any<CancellationToken>()).Returns(_transaction);
        _admin = AdminUser.Create("a@zebda.test", "مدير", "h", false, _time.GetUtcNow());
        _role = AdminRole.Create("CatalogManager", null, ["catalog.read"], true, _time.GetUtcNow());
        _admins.GetByIdAsync(_admin.Id, false, Arg.Any<CancellationToken>()).Returns(_admin);
        _roles.GetByIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(c => c.Arg<IReadOnlyCollection<Guid>>().Contains(_role.Id) ? [_role] : []);
    }

    private UpdateAdminUserHandler Handler() =>
        new(_unitOfWork, Substitute.For<IAdminManagersLock>(), _admins, _roles, _tokens, _time);

    [Fact]
    public async Task LeavingNoActiveManager_Returns409_WithoutCommitting()
    {
        _admins.CountActiveManagersAsync(Arg.Any<CancellationToken>()).Returns(0);

        var result = await Handler().HandleAsync(new UpdateAdminUserCommand(_admin.Id, 7, new UpdateAdminUserRequest("مدير", [_role.Id], false)), CancellationToken.None);

        result.Error.ShouldBe(IdentityErrors.LastAdminManager);
        await _transaction.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
        await _tokens.DidNotReceive().RevokeAllAsync(Arg.Any<Guid>(), Arg.Any<Guid?>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
        _admins.Received(1).SetExpectedVersion(_admin, 7);
    }

    [Fact]
    public async Task Deactivation_RevokesSessions_AndCommits()
    {
        _admins.CountActiveManagersAsync(Arg.Any<CancellationToken>()).Returns(1);

        var result = await Handler().HandleAsync(new UpdateAdminUserCommand(_admin.Id, 7, new UpdateAdminUserRequest("مدير جديد", [_role.Id], false)), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Value.IsActive.ShouldBeFalse();
        result.Value.Value.Roles.ShouldHaveSingleItem().Name.ShouldBe("CatalogManager");
        await _tokens.Received(1).RevokeAllAsync(_admin.Id, null, _time.GetUtcNow(), Arg.Any<CancellationToken>());
        await _transaction.Received(1).CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task StaleVersion_Returns412()
    {
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(Task.FromException(new ConcurrencyConflictException()));

        var result = await Handler().HandleAsync(new UpdateAdminUserCommand(_admin.Id, 1, new UpdateAdminUserRequest("مدير", [_role.Id], true)), CancellationToken.None);

        result.Error.ShouldBe(IdentityErrors.PreconditionFailed);
    }

    [Fact]
    public async Task UnknownUserOrRole()
    {
        (await Handler().HandleAsync(new UpdateAdminUserCommand(Guid.CreateVersion7(), 1, new UpdateAdminUserRequest("x", [], true)), CancellationToken.None))
            .Error.ShouldBe(IdentityErrors.NotFound);
        var unknownRole = await Handler().HandleAsync(new UpdateAdminUserCommand(_admin.Id, 1, new UpdateAdminUserRequest("x", [Guid.CreateVersion7()], true)), CancellationToken.None);
        unknownRole.Error.FieldErrors!.Keys.ShouldBe(["roleIds"]);
    }
}

public class IdentityAccessGuardTests
{
    private readonly ICustomerRepository _customers = Substitute.For<ICustomerRepository>();
    private readonly IAdminUserRepository _admins = Substitute.For<IAdminUserRepository>();

    [Theory]
    [InlineData(CustomerStatus.Active, true, true, AccessCheck.Allowed)]
    [InlineData(CustomerStatus.Active, false, true, AccessCheck.ProfileIncomplete)]
    [InlineData(CustomerStatus.Active, false, false, AccessCheck.Allowed)]
    [InlineData(CustomerStatus.Blocked, true, true, AccessCheck.CustomerBlocked)]
    [InlineData(CustomerStatus.PendingDeletion, true, true, AccessCheck.Unauthorized)]
    [InlineData(CustomerStatus.Deleted, true, false, AccessCheck.Unauthorized)]
    public async Task Customer(CustomerStatus status, bool complete, bool requireComplete, AccessCheck expected)
    {
        var id = Guid.CreateVersion7();
        _customers.GetAccessAsync(id, Arg.Any<CancellationToken>()).Returns(new CustomerAccess(status, complete));

        (await new IdentityAccessGuard(_customers, _admins).CheckCustomerAsync(id, requireComplete, CancellationToken.None)).ShouldBe(expected);
    }

    [Theory]
    [InlineData(true, false, false, AccessCheck.Allowed)]
    [InlineData(true, true, false, AccessCheck.PasswordChangeRequired)]
    [InlineData(true, true, true, AccessCheck.Allowed)]
    [InlineData(false, false, true, AccessCheck.Unauthorized)]
    public async Task Admin(bool active, bool mustChange, bool allowPending, AccessCheck expected)
    {
        var id = Guid.CreateVersion7();
        _admins.GetAccessAsync(id, Arg.Any<CancellationToken>()).Returns(new AdminAccess(active, mustChange));

        (await new IdentityAccessGuard(_customers, _admins).CheckAdminAsync(id, allowPending, CancellationToken.None)).ShouldBe(expected);
    }

    [Fact]
    public async Task UnknownAccounts_AreUnauthorized()
    {
        var guard = new IdentityAccessGuard(_customers, _admins);

        (await guard.CheckCustomerAsync(Guid.CreateVersion7(), false, CancellationToken.None)).ShouldBe(AccessCheck.Unauthorized);
        (await guard.CheckAdminAsync(Guid.CreateVersion7(), true, CancellationToken.None)).ShouldBe(AccessCheck.Unauthorized);
    }
}
