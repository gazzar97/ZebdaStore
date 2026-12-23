using FluentValidation.TestHelper;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Zebda.Application.Abstractions;
using Zebda.Application.Common.Paging;
using Zebda.Application.Identity.Abstractions;
using Zebda.Application.Identity.AdminCustomers;
using Zebda.Application.Identity.Contracts;
using Zebda.Application.Ordering;
using Zebda.Application.Ordering.Admin;
using Zebda.Domain.Identity;
using Zebda.Domain.Ordering;

namespace Zebda.Application.Tests.Identity;

/// <summary>P4 Part B (B6) design note 4: block/unblock run under the per-phone lock, then the row lock, in one transaction.</summary>
public class AdminCustomerStatusHandlerTests
{
    private const string Phone = "+201001234567";

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 18, 10, 0, 0, TimeSpan.Zero));
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly IUnitOfWorkTransaction _transaction = Substitute.For<IUnitOfWorkTransaction>();
    private readonly ICustomerRepository _customers = Substitute.For<ICustomerRepository>();
    private readonly IRefreshTokenRepository _tokens = Substitute.For<IRefreshTokenRepository>();
    private readonly IPhoneLock _phoneLock = Substitute.For<IPhoneLock>();
    private readonly Customer _customer = Customer.Register(PhoneNumber.Parse(Phone).Value, SignupChannel.App, new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero));

    public AdminCustomerStatusHandlerTests()
    {
        _unitOfWork.BeginTransactionAsync(Arg.Any<CancellationToken>()).Returns(_transaction);
        _customers.GetPhoneAsync(_customer.Id, Arg.Any<CancellationToken>()).Returns(Phone);
        _customers.GetForUpdateAsync(_customer.Id, Arg.Any<CancellationToken>()).Returns(_customer);
    }

    private AdminBlockCustomerHandler Block() => new(_customers, _tokens, _phoneLock, _unitOfWork, _time);

    private AdminUnblockCustomerHandler Unblock() => new(_customers, _phoneLock, _unitOfWork, _time);

    private static AdminBlockCustomerCommand BlockCommand(Guid id, string reason = "  مسيء  ") => new(id, new AdminBlockCustomerRequest(reason));

    [Fact]
    public async Task Block_ReadsThePhone_LocksIt_ThenTheRow_RevokesTokens_SavesAndCommits()
    {
        var result = await Block().HandleAsync(BlockCommand(_customer.Id), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        _customer.Status.ShouldBe(CustomerStatus.Blocked);
        _customer.BlockedReason.ShouldBe("مسيء");
        Received.InOrder(() =>
        {
            _customers.GetPhoneAsync(_customer.Id, Arg.Any<CancellationToken>());
            _unitOfWork.BeginTransactionAsync(Arg.Any<CancellationToken>());
            _phoneLock.LockAsync(Phone, Arg.Any<CancellationToken>());
            _customers.GetForUpdateAsync(_customer.Id, Arg.Any<CancellationToken>());
            _tokens.RevokeAllAsync(_customer.Id, _time.GetUtcNow(), Arg.Any<CancellationToken>());
            _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>());
            _transaction.CommitAsync(Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task Block_OfABlockedCustomer_IsANoOp_WithoutRevokeOrSave()
    {
        _customer.Block("قديم", _time.GetUtcNow());

        var result = await Block().HandleAsync(BlockCommand(_customer.Id), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        _customer.BlockedReason.ShouldBe("قديم");
        await _tokens.DidNotReceive().RevokeAllAsync(Arg.Any<Guid>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        await _transaction.Received(1).CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Block_OfAPendingDeletionCustomer_Is409_AndNothingIsWritten()
    {
        _customer.RequestDeletion(_time.GetUtcNow());

        var result = await Block().HandleAsync(BlockCommand(_customer.Id), CancellationToken.None);

        result.Error.ShouldBe(IdentityErrors.StatusTransitionInvalid);
        await _phoneLock.Received(1).LockAsync(Phone, Arg.Any<CancellationToken>());
        await _tokens.DidNotReceive().RevokeAllAsync(Arg.Any<Guid>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        await _transaction.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
        await _transaction.Received(1).DisposeAsync();
    }

    [Fact]
    public async Task UnknownCustomer_Is404_WithoutATransaction()
    {
        var id = Guid.CreateVersion7();
        _customers.GetPhoneAsync(id, Arg.Any<CancellationToken>()).Returns((string?)null);

        (await Block().HandleAsync(BlockCommand(id), CancellationToken.None)).Error.ShouldBe(IdentityErrors.NotFound);
        (await Unblock().HandleAsync(new AdminUnblockCustomerCommand(id), CancellationToken.None)).Error.ShouldBe(IdentityErrors.NotFound);

        await _unitOfWork.DidNotReceive().BeginTransactionAsync(Arg.Any<CancellationToken>());
        await _phoneLock.DidNotReceive().LockAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CustomerGoneAfterTheLock_Is404()
    {
        _customers.GetForUpdateAsync(_customer.Id, Arg.Any<CancellationToken>()).Returns((Customer?)null);

        (await Block().HandleAsync(BlockCommand(_customer.Id), CancellationToken.None)).Error.ShouldBe(IdentityErrors.NotFound);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Unblock_ActivatesUnderTheLock_WithoutTouchingTokens()
    {
        _customer.Block("سبب", _time.GetUtcNow());

        var result = await Unblock().HandleAsync(new AdminUnblockCustomerCommand(_customer.Id), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        _customer.Status.ShouldBe(CustomerStatus.Active);
        _customer.BlockedReason.ShouldBeNull();
        Received.InOrder(() =>
        {
            _unitOfWork.BeginTransactionAsync(Arg.Any<CancellationToken>());
            _phoneLock.LockAsync(Phone, Arg.Any<CancellationToken>());
            _customers.GetForUpdateAsync(_customer.Id, Arg.Any<CancellationToken>());
            _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>());
            _transaction.CommitAsync(Arg.Any<CancellationToken>());
        });
        await _tokens.DidNotReceive().RevokeAllAsync(Arg.Any<Guid>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Unblock_OfAnActiveCustomer_IsANoOp()
    {
        var result = await Unblock().HandleAsync(new AdminUnblockCustomerCommand(_customer.Id), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        await _transaction.Received(1).CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Block_WithoutAReason_IsAProgrammingError() =>
        await Should.ThrowAsync<InvalidOperationException>(() => Block().HandleAsync(new AdminBlockCustomerCommand(_customer.Id, new AdminBlockCustomerRequest(null)), CancellationToken.None));
}

/// <summary>P4 Part B (B6): field rules of 06 §3.4.</summary>
public class AdminCustomerValidatorTests
{
    private readonly AdminBlockCustomerRequestValidator _block = new();
    private readonly AdminListCustomersQueryValidator _list = new();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("abc\0def")]
    public void Block_RequiresAReason_ThatCanBeStored(string? reason) =>
        _block.TestValidate(new AdminBlockCustomerRequest(reason)).ShouldHaveValidationErrorFor("reason");

    [Fact]
    public void Block_Reason_Is1To200_AfterTrimming()
    {
        _block.TestValidate(new AdminBlockCustomerRequest("  " + new string('س', 200) + "  ")).ShouldNotHaveAnyValidationErrors();
        _block.TestValidate(new AdminBlockCustomerRequest(new string('س', 201))).ShouldHaveValidationErrorFor("reason");
        _block.TestValidate(new AdminBlockCustomerRequest("س")).ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("Active", true)]
    [InlineData("blocked", true)]
    [InlineData(" PendingDeletion ", true)]
    [InlineData("Deleted", true)]
    [InlineData("1", false)]
    [InlineData("Unknown", false)]
    public void List_Status_MustBeACustomerStatusName(string? status, bool valid)
    {
        var result = _list.TestValidate(new AdminListCustomersQuery(Status: status));
        if (valid)
        {
            result.ShouldNotHaveValidationErrorFor(q => q.Status);
        }
        else
        {
            result.ShouldHaveValidationErrorFor(q => q.Status);
        }
    }

    [Fact]
    public void List_StatusFilter_ParsesCaseInsensitively() =>
        new AdminListCustomersQuery(Status: "pendingdeletion").StatusFilter.ShouldBe(CustomerStatus.PendingDeletion);

    [Fact]
    public void List_Q_IsAtMost100_AfterTrimming_AndPagingIsChecked()
    {
        _list.TestValidate(new AdminListCustomersQuery(Q: " " + new string('a', 100) + " ")).ShouldNotHaveAnyValidationErrors();
        _list.TestValidate(new AdminListCustomersQuery(Q: new string('a', 101))).ShouldHaveValidationErrorFor(q => q.Q);
        _list.TestValidate(new AdminListCustomersQuery(Page: 0)).ShouldHaveValidationErrorFor(q => q.Page);
        _list.TestValidate(new AdminListCustomersQuery(PageSize: 101)).ShouldHaveValidationErrorFor(q => q.PageSize);
    }

    [Fact]
    public void CustomerOrders_Paging_IsChecked()
    {
        var validator = new AdminListCustomerOrdersQueryValidator();
        validator.TestValidate(new AdminListCustomerOrdersQuery(Guid.NewGuid())).ShouldNotHaveAnyValidationErrors();
        validator.TestValidate(new AdminListCustomerOrdersQuery(Guid.NewGuid(), 0, 101)).Errors.Count.ShouldBe(2);
    }
}

/// <summary>P4 Part B (B6): <c>GET /admin/customers/{id}/orders</c> reuses Part A's admin list query.</summary>
public class AdminListCustomerOrdersHandlerTests
{
    private readonly ICustomerDirectory _customers = Substitute.For<ICustomerDirectory>();
    private readonly IQueryHandler<AdminListOrdersQuery, PagedResponse<AdminOrderListItem>> _orders =
        Substitute.For<IQueryHandler<AdminListOrdersQuery, PagedResponse<AdminOrderListItem>>>();

    [Fact]
    public async Task KnownCustomer_DelegatesToTheAdminListWithOnlyTheCustomerFilter()
    {
        var id = Guid.CreateVersion7();
        var page = new PagedResponse<AdminOrderListItem>([], 2, 5, 0);
        _customers.ExistsAsync(id, Arg.Any<CancellationToken>()).Returns(true);
        _orders.HandleAsync(Arg.Any<AdminListOrdersQuery>(), Arg.Any<CancellationToken>()).Returns(page);

        var result = await new AdminListCustomerOrdersHandler(_customers, _orders).HandleAsync(new AdminListCustomerOrdersQuery(id, 2, 5), CancellationToken.None);

        result.Value.ShouldBeSameAs(page);
        await _orders.Received(1).HandleAsync(
            Arg.Is<AdminListOrdersQuery>(q => q.CustomerId == id && q.Page == 2 && q.PageSize == 5 && q.Status == null && q.Q == null && q.From == null && q.To == null && q.IsGroup == null),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UnknownCustomer_Is404()
    {
        var result = await new AdminListCustomerOrdersHandler(_customers, _orders).HandleAsync(new AdminListCustomerOrdersQuery(Guid.CreateVersion7()), CancellationToken.None);

        result.Error.ShouldBe(OrderErrors.NotFound);
        await _orders.DidNotReceive().HandleAsync(Arg.Any<AdminListOrdersQuery>(), Arg.Any<CancellationToken>());
    }
}
