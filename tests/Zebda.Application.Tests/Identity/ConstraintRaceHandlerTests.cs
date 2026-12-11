using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Zebda.Application.Abstractions;
using Zebda.Application.Identity;
using Zebda.Application.Identity.Abstractions;
using Zebda.Application.Identity.Admin;
using Zebda.Domain.Identity;

namespace Zebda.Application.Tests.Identity;

/// <summary>S2/S3: races that slip past a handler's pre-check surface as the documented business errors.</summary>
public class ConstraintRaceHandlerTests
{
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 10, 10, 0, 0, TimeSpan.Zero));
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly IUnitOfWorkTransaction _transaction = Substitute.For<IUnitOfWorkTransaction>();
    private readonly IAdminUserRepository _admins = Substitute.For<IAdminUserRepository>();
    private readonly IAdminRoleRepository _roles = Substitute.For<IAdminRoleRepository>();
    private readonly IAdminManagersLock _lock = Substitute.For<IAdminManagersLock>();

    public ConstraintRaceHandlerTests() =>
        _unitOfWork.BeginTransactionAsync(Arg.Any<CancellationToken>()).Returns(_transaction);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private void SaveThrows(ConstraintViolationKind kind, string constraintName) =>
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(new ConstraintViolationException(kind, constraintName, new InvalidOperationException("db")));

    [Fact]
    public async Task CreateAdminUser_UniqueViolation_ReturnsEmailTaken()
    {
        var role = AdminRole.Create("Support", null, ["orders.read"], isSystem: false, _time.GetUtcNow());
        _roles.GetByIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([role]);
        var hasher = Substitute.For<IPasswordHasher>();
        hasher.Hash(Arg.Any<string>()).Returns("hash");
        var generator = Substitute.For<ITemporaryPasswordGenerator>();
        generator.Generate().Returns("Temp-Password-16");
        SaveThrows(ConstraintViolationKind.Unique, IdentityConstraints.AdminUserEmail);
        var handler = new CreateAdminUserHandler(_unitOfWork, _admins, _roles, hasher, generator, _time);

        var result = await handler.HandleAsync(new CreateAdminUserRequest("race@zebda.test", "مستخدم", [role.Id]), Ct);

        result.Error.ShouldBe(IdentityErrors.AdminEmailTaken);
    }

    [Fact]
    public async Task CreateRole_UniqueViolation_ReturnsRoleNameTaken()
    {
        SaveThrows(ConstraintViolationKind.Unique, IdentityConstraints.AdminRoleNameLower);
        var handler = new CreateRoleHandler(_unitOfWork, _roles, _time);

        var result = await handler.HandleAsync(new RoleRequest("مراجع", ["orders.read"]), Ct);

        result.Error.ShouldBe(IdentityErrors.RoleNameTaken);
    }

    [Fact]
    public async Task CreateRole_UniqueViolationOfAnotherConstraint_IsNotMislabelled()
    {
        SaveThrows(ConstraintViolationKind.Unique, "ux_some_future_constraint");
        var handler = new CreateRoleHandler(_unitOfWork, _roles, _time);

        var ex = await Should.ThrowAsync<ConstraintViolationException>(() => handler.HandleAsync(new RoleRequest("مراجع", ["orders.read"]), Ct));

        ex.ConstraintName.ShouldBe("ux_some_future_constraint");
    }

    [Fact]
    public async Task DeleteRole_ForeignKeyViolationOfAnotherConstraint_IsNotMislabelled()
    {
        var role = AdminRole.Create("مراجع", null, ["orders.read"], isSystem: false, _time.GetUtcNow());
        _roles.GetByIdAsync(role.Id, Arg.Any<CancellationToken>()).Returns(role);
        SaveThrows(ConstraintViolationKind.ForeignKey, "fk_some_future_reference");
        var handler = new DeleteRoleHandler(_unitOfWork, _lock, _roles);

        await Should.ThrowAsync<ConstraintViolationException>(() => handler.HandleAsync(new DeleteRoleCommand(role.Id), Ct));
    }

    [Fact]
    public async Task DeleteRole_TakesTheManagersLock_AndMapsAForeignKeyViolationToRoleInUse()
    {
        var role = AdminRole.Create("مراجع", null, ["orders.read"], isSystem: false, _time.GetUtcNow());
        _roles.GetByIdAsync(role.Id, Arg.Any<CancellationToken>()).Returns(role);
        _roles.CountUsersAsync(role.Id, Arg.Any<CancellationToken>()).Returns(0);
        SaveThrows(ConstraintViolationKind.ForeignKey, IdentityConstraints.AdminUserRoleRole);
        var handler = new DeleteRoleHandler(_unitOfWork, _lock, _roles);

        var result = await handler.HandleAsync(new DeleteRoleCommand(role.Id), Ct);

        result.Error.ShouldBe(IdentityErrors.RoleInUse);
        await _lock.Received(1).LockAsync(Arg.Any<CancellationToken>());
        await _transaction.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DeleteRole_Success_CommitsUnderTheLock()
    {
        var role = AdminRole.Create("مراجع", null, ["orders.read"], isSystem: false, _time.GetUtcNow());
        _roles.GetByIdAsync(role.Id, Arg.Any<CancellationToken>()).Returns(role);
        var handler = new DeleteRoleHandler(_unitOfWork, _lock, _roles);

        var result = await handler.HandleAsync(new DeleteRoleCommand(role.Id), Ct);

        result.IsSuccess.ShouldBeTrue();
        Received.InOrder(() =>
        {
            _lock.LockAsync(Arg.Any<CancellationToken>());
            _roles.Remove(role);
            _transaction.CommitAsync(Arg.Any<CancellationToken>());
        });
    }
}
