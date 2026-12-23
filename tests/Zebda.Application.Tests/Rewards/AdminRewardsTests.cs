using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Zebda.Application.Abstractions;
using Zebda.Application.Identity.Contracts;
using Zebda.Application.Ordering.Contracts;
using Zebda.Application.Platform.Contracts;
using Zebda.Application.Rewards.Abstractions;
using Zebda.Application.Rewards.Admin;
using Zebda.Domain.Common;
using Zebda.Domain.Rewards;

namespace Zebda.Application.Tests.Rewards;

/// <summary>P5 A4a: validators, the adjustment handler and the admin ledger. The rules are tested in the domain, the SQL in the integration tests.</summary>
public class AdminRewardsTests
{
    private static readonly Guid CustomerId = Guid.CreateVersion7();
    private static readonly Guid AdminId = Guid.CreateVersion7();
    private static readonly Guid Key = Guid.CreateVersion7();
    private static readonly DateTimeOffset Now = new(2026, 12, 23, 10, 0, 0, TimeSpan.Zero);

    private readonly ICustomerDirectory _customers = Substitute.For<ICustomerDirectory>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly IUnitOfWorkTransaction _transaction = Substitute.For<IUnitOfWorkTransaction>();
    private readonly IRewardAccountRepository _accounts = Substitute.For<IRewardAccountRepository>();
    private readonly IAppSettings _settings = Substitute.For<IAppSettings>();
    private readonly IAuditTrail _audit = Substitute.For<IAuditTrail>();
    private readonly IAdminUserDirectory _admins = Substitute.For<IAdminUserDirectory>();
    private readonly ICurrentActor _actor = Substitute.For<ICurrentActor>();
    private readonly IRewardQueries _queries = Substitute.For<IRewardQueries>();
    private readonly IOrderReferences _orders = Substitute.For<IOrderReferences>();
    private readonly FakeTimeProvider _time = new(Now);
    private readonly RewardAccount _account = RewardAccount.Open(CustomerId, Now);

    public AdminRewardsTests()
    {
        _customers.ExistsAsync(CustomerId, Ct).Returns(true);
        _unitOfWork.BeginTransactionAsync(Ct).Returns(_transaction);
        _settings.GetRewardsAsync(Ct).Returns(new RewardsSettings(90));
        _admins.GetByIdsAsync(default!, Ct).ReturnsForAnyArgs(new Dictionary<Guid, AdminUserSummary> { [AdminId] = new(AdminId, "a@zebda.test", "منى المسؤولة") });
        _actor.Kind.Returns(ActorKind.Admin);
        _actor.Id.Returns(AdminId);
        _account.Load([], []);
        _accounts.LockForAdjustmentAsync(default, default, default, default, Ct).ReturnsForAnyArgs(_account);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(1, "abc", null)]
    [InlineData(-1, "  abc  ", null)]
    [InlineData(10_000_000, "سبب", null)]
    [InlineData(-10_000_000, "سبب", null)]
    [InlineData(0, "سبب", "Amount")]
    [InlineData(10_000_001, "سبب", "Amount")]
    [InlineData(-10_000_001, "سبب", "Amount")]
    [InlineData(long.MinValue, "سبب", "Amount")]
    [InlineData(5, null, "reason")]
    [InlineData(5, "", "reason")]
    [InlineData(5, "      ", "reason")]
    [InlineData(5, " ab ", "reason")]
    [InlineData(5, "abc\0def", "reason")]
    public void AdjustValidator_ReportsTheField(long amount, string? reason, string? field)
    {
        var errors = new AdjustRewardsRequestValidator().Validate(new AdjustRewardsRequest(amount, reason)).Errors;

        errors.Select(e => e.PropertyName).ShouldBe(field is null ? [] : [field]);
    }

    [Theory]
    [InlineData(200, true)]
    [InlineData(201, false)]
    public void AdjustValidator_ReasonLength_IsCountedAfterTrimming(int length, bool valid) =>
        new AdjustRewardsRequestValidator().Validate(new AdjustRewardsRequest(5, "  " + new string('س', length) + "  ")).IsValid.ShouldBe(valid);

    /// <summary>The message must follow the one constant (Q13 may lower it).</summary>
    [Fact]
    public void AdjustValidator_NamesTheLimitInPounds() =>
        new AdjustRewardsRequestValidator().Validate(new AdjustRewardsRequest(RewardAdjustmentLimits.MaxAmount + 1, "سبب"))
            .Errors.Single().ErrorMessage.ShouldBe("المبلغ يجب ألا يزيد عن 100,000 جنيه");

    [Theory]
    [InlineData(1, 1, null)]
    [InlineData(int.MaxValue, 100, null)]
    [InlineData(0, 20, "Page")]
    [InlineData(1, 0, "PageSize")]
    [InlineData(1, 101, "PageSize")]
    public void LedgerValidator_ChecksPaging(int page, int pageSize, string? field) =>
        new GetCustomerRewardLedgerQueryValidator().Validate(new GetCustomerRewardLedgerQuery(CustomerId, page, pageSize))
            .Errors.Select(e => e.PropertyName).ShouldBe(field is null ? [] : [field]);

    [Fact]
    public async Task Addition_ReadsTheSettingOnce_AndSavesRowAndAuditTogether()
    {
        _settings.GetRewardsAsync(Ct).Returns(new RewardsSettings(30));

        var item = (await AdjustAsync(1500, "  تعويض عن تأخير  ")).Value;

        var row = _account.NewEntries.ShouldHaveSingleItem();
        item.ShouldBe(new AdminRewardLedgerItem(
            row.Id, RewardEntryType.Adjustment, RewardEntryState.Available, 1500, 1500, "تعديل من خدمة العملاء", "تعويض عن تأخير", null, null, "منى المسؤولة",
            Now.AddDays(30).UtcDateTime, Now.UtcDateTime));
        (row.SourceId, row.CreatedByAdminId).ShouldBe((Key, AdminId));
        await _settings.Received(1).GetRewardsAsync(Ct);
        await _accounts.Received(1).LockForAdjustmentAsync(CustomerId, Key, true, Now, Ct);
        await _unitOfWork.Received(1).SaveChangesAsync(Ct);
        Received.InOrder(() =>
        {
            _customers.ExistsAsync(CustomerId, Ct);
            _unitOfWork.BeginTransactionAsync(Ct);
            _settings.GetRewardsAsync(Ct);
            _accounts.BeginOperation();
            _accounts.LockForAdjustmentAsync(CustomerId, Key, true, Now, Ct);
            _accounts.AddNewRows(_account);
            _audit.Record("reward_adjustment", "create", row.Id, Arg.Is<object?>(before => before == null), Arg.Is<object?>(after => after != null));
            _unitOfWork.SaveChangesAsync(Ct);
            _transaction.CommitAsync(Ct);
        });
    }

    [Fact]
    public async Task Deduction_DoesNotReadTheSetting_NorCreateAnAccount()
    {
        _account.Adjust(Guid.CreateVersion7(), 1000, "رصيد", AdminId, 90, Now);
        _account.Load([.. _account.NewEntries], []);

        var item = (await AdjustAsync(-400, "تصحيح")).Value;

        (item.Amount, item.Remaining, item.ExpiresAt).ShouldBe((-400, null, null));
        await _settings.DidNotReceiveWithAnyArgs().GetRewardsAsync(Ct);
        await _accounts.Received(1).LockForAdjustmentAsync(CustomerId, Key, false, Now, Ct);
        await _transaction.Received(1).CommitAsync(Ct);
    }

    [Fact]
    public async Task UnknownCustomer_IsNotFound_BeforeAnyTransaction()
    {
        _customers.ExistsAsync(CustomerId, Ct).Returns(false);

        (await AdjustAsync(1500)).Error.Code.ShouldBe("common.not_found");

        await _unitOfWork.DidNotReceiveWithAnyArgs().BeginTransactionAsync(Ct);
    }

    [Fact]
    public async Task DeductionAboveTheCredit_IsInsufficient_AndWritesNothing()
    {
        var error = (await AdjustAsync(-1)).Error;

        (error.Code, error.Title, error.Type).ShouldBe(("rewards.insufficient_balance", "رصيد العميل لا يكفي لهذا الخصم", ErrorType.Conflict));
        await ShouldHaveWrittenNothingAsync();
    }

    [Theory]
    [InlineData(1500, "سبب", null)]
    [InlineData(1501, "سبب", "common.idempotency_key_reused")]
    [InlineData(1500, "سبب آخر", "common.idempotency_key_reused")]
    public async Task AKeyThatIsAlreadyInTheLedger_GivesTheSameItem_OrAConflict(long amount, string reason, string? error)
    {
        var first = (await AdjustAsync(1500)).Value;
        var stored = _account.NewEntries.Single();
        _account.Load([stored], [stored]);
        _time.Advance(TimeSpan.FromDays(3));
        _settings.GetRewardsAsync(Ct).Returns(new RewardsSettings(30));
        foreach (var substitute in new object[] { _accounts, _audit, _unitOfWork, _transaction })
        {
            substitute.ClearReceivedCalls();
        }

        var again = await AdjustAsync(amount, reason);

        if (error is null)
        {
            again.Value.ShouldBe(first);
        }
        else
        {
            again.Error.Code.ShouldBe(error);
            again.Error.Type.ShouldBe(ErrorType.Unprocessable);
        }

        await ShouldHaveWrittenNothingAsync();
    }

    /// <summary>Two customers have different balance locks, so only the unique index sees the same key.</summary>
    [Fact]
    public async Task TheUniqueKeyViolation_IsAReusedKey_AndAnyOtherViolationIsThrown()
    {
        _unitOfWork.SaveChangesAsync(Ct).ThrowsAsync(new ConstraintViolationException(ConstraintViolationKind.Unique, "ux_reward_ledger_source", new InvalidOperationException()));
        (await AdjustAsync(1500)).Error.Code.ShouldBe("common.idempotency_key_reused");

        _account.Load([], []);
        _unitOfWork.SaveChangesAsync(Ct).ThrowsAsync(new ConstraintViolationException(ConstraintViolationKind.Unique, "ux_other", new InvalidOperationException()));
        await Should.ThrowAsync<ConstraintViolationException>(() => AdjustAsync(1500));

        await _transaction.DidNotReceive().CommitAsync(Ct);
    }

    [Theory]
    [InlineData(ActorKind.Customer)]
    [InlineData(ActorKind.System)]
    [InlineData(ActorKind.Anonymous)]
    public async Task OnlyAnAdmin_CanAdjust(ActorKind kind)
    {
        _actor.Kind.Returns(kind);

        await Should.ThrowAsync<InvalidOperationException>(() => AdjustAsync(1500));

        await _unitOfWork.DidNotReceiveWithAnyArgs().BeginTransactionAsync(Ct);
    }

    /// <summary>PostgreSQL would cut the times to microseconds, and a repeat would then answer differently.</summary>
    [Fact]
    public async Task Times_HaveThePrecisionOfTheDatabase()
    {
        _time.Advance(TimeSpan.FromTicks(1_234_567));

        var item = (await AdjustAsync(1500)).Value;

        item.CreatedAt.ShouldBe(Now.AddTicks(1_234_560).UtcDateTime);
        item.ExpiresAt.ShouldBe(Now.AddTicks(1_234_560).AddDays(90).UtcDateTime);
    }

    [Fact]
    public async Task Ledger_MapsEveryRow_WithOneCallForOrdersAndOneForAdmins()
    {
        var (order, unknownOrder, goneAdmin) = (Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7());
        _queries.GetAdminBalanceAsync(CustomerId, Now, Ct).Returns((-500, 70));
        _queries.GetAdminLedgerPageAsync(CustomerId, 2, 6, Ct).Returns(([
            Row(RewardEntryType.Adjustment, 1000, remaining: 0, reason: "تعويض", admin: AdminId, expiresAt: Now.AddDays(90)),
            Row(RewardEntryType.Adjustment, -5, reason: "تصحيح", admin: goneAdmin),
            Row(RewardEntryType.SpendReversed, 300, order, remaining: 300, expiresAt: Now.AddDays(7)),
            Row(RewardEntryType.Spent, -300, order),
            Row(RewardEntryType.Spent, -10, unknownOrder),
            Row(RewardEntryType.Reversed, 0),
        ], 12));
        _orders.GetAsync(default!, Ct).ReturnsForAnyArgs(new Dictionary<Guid, OrderReference> { [order] = new(order, "ZB-260001", "أحمد") });

        var response = (await LedgerAsync(2, 6)).Value;

        (response.Available, response.Pending, response.DefaultExpiryDays).ShouldBe((-500, 70, 90));
        (response.Entries.Page, response.Entries.PageSize, response.Entries.TotalCount).ShouldBe((2, 6, 12));
        response.Entries.Items.Select(i => (i.Amount, i.Remaining, i.Reason, i.OrderId, i.OrderNumber, i.AdminFullName, i.ExpiresAt)).ShouldBe(
        [
            (1000, 0, "تعويض", null, null, "منى المسؤولة", Now.AddDays(90).UtcDateTime),
            (-5, null, "تصحيح", null, null, null, null),
            (300, 300, null, order, "ZB-260001", null, Now.AddDays(7).UtcDateTime),
            (-300, null, null, order, "ZB-260001", null, null),
            (-10, null, null, unknownOrder, null, null, null),
            (0, null, null, null, null, null, null),
        ]);
        response.Entries.Items[5].Label.ShouldBe("سحب مكافأة بعد إرجاع الطلب");
        await _orders.Received(1).GetAsync(Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 2), Ct);
        _orders.ReceivedCalls().Count().ShouldBe(1);
        await _admins.Received(1).GetByIdsAsync(Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 2), Ct);
        _admins.ReceivedCalls().Count().ShouldBe(1);
    }

    [Fact]
    public async Task Ledger_WithoutRows_AsksNoOtherModule_AndAnUnknownCustomerIsNotFound()
    {
        _queries.GetAdminLedgerPageAsync(CustomerId, 1, 20, Ct).Returns(([], 0));

        var response = (await LedgerAsync(1, 20)).Value;

        response.Entries.Items.ShouldBeEmpty();
        _orders.ReceivedCalls().ShouldBeEmpty();
        _admins.ReceivedCalls().ShouldBeEmpty();

        _customers.ExistsAsync(CustomerId, Ct).Returns(false);
        (await LedgerAsync(1, 20)).Error.Code.ShouldBe("common.not_found");
    }

    private Task<Result<AdminRewardLedgerItem>> AdjustAsync(long amount, string reason = "سبب") =>
        new AdjustRewardsHandler(_customers, _unitOfWork, _accounts, _settings, _audit, _admins, _actor, _time)
            .HandleAsync(new AdjustRewardsCommand(CustomerId, Key, new AdjustRewardsRequest(amount, reason)), Ct);

    private Task<Result<AdminCustomerRewardsResponse>> LedgerAsync(int page, int pageSize) =>
        new GetCustomerRewardLedgerHandler(_customers, _queries, _settings, _orders, _admins, _time)
            .HandleAsync(new GetCustomerRewardLedgerQuery(CustomerId, page, pageSize), Ct);

    private async Task ShouldHaveWrittenNothingAsync()
    {
        _accounts.DidNotReceiveWithAnyArgs().AddNewRows(default!);
        _audit.ReceivedCalls().ShouldBeEmpty();
        await _unitOfWork.DidNotReceiveWithAnyArgs().SaveChangesAsync(Ct);
        await _transaction.DidNotReceive().CommitAsync(Ct);
        await _transaction.Received(1).DisposeAsync();
    }

    private static AdminRewardLedgerRow Row(
        RewardEntryType type, long amount, Guid? source = null, long? remaining = null, string? reason = null, Guid? admin = null, DateTimeOffset? expiresAt = null) =>
        new(Guid.CreateVersion7(), type, RewardEntryState.Available, amount, remaining, source ?? Guid.CreateVersion7(), reason, admin, expiresAt, Now);
}
