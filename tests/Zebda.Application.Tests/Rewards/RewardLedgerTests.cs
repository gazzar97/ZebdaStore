using NSubstitute;
using Zebda.Application.Abstractions;
using Zebda.Application.Rewards;
using Zebda.Application.Rewards.Abstractions;
using Zebda.Application.Rewards.Contracts;
using Zebda.Domain.Rewards;

namespace Zebda.Application.Tests.Rewards;

/// <summary>P5 A1: lock order and "unknown fails before any write". The rules are tested in the domain, the SQL in the integration tests.</summary>
public class RewardLedgerTests
{
    private static readonly Guid[] Customers = [.. Enumerable.Range(0, 5).Select(_ => Guid.CreateVersion7()).Order()];

    private readonly IRewardAccountRepository _accounts = Substitute.For<IRewardAccountRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly List<Guid> _locked = [];

    public RewardLedgerTests() =>
        _accounts.LockAsync(default, default!, default, Ct).ReturnsForAnyArgs(call =>
        {
            _locked.Add(call.Arg<Guid>());
            var account = RewardAccount.Open(call.Arg<Guid>(), DateTimeOffset.UnixEpoch);
            account.Load([], []);
            return account;
        });

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Accounts_AreLockedOnce_InAscendingCustomerId()
    {
        var credits = Customers.Reverse().Concat(Customers).Select(c => new PendingCredit(Guid.CreateVersion7(), c, 100)).ToList();

        await Ledger().AddPendingAsync(credits, Ct);

        _locked.ShouldBe(Customers);
        _accounts.Received(5).AddNewRows(Arg.Is<RewardAccount>(a => a.NewEntries.Count == 2));
        await _unitOfWork.Received(1).SaveChangesAsync(Ct);
    }

    [Fact]
    public async Task OneUnknownReward_FailsTheWholeCall_BeforeAnyLockOrWrite()
    {
        var known = Guid.CreateVersion7();
        var unknown = Guid.CreateVersion7();
        _accounts.FindRewardOwnersAsync(default!, Ct).ReturnsForAnyArgs(new Dictionary<Guid, Guid> { [known] = Customers[0] });

        var ex = await Should.ThrowAsync<InvalidOperationException>(() => Ledger().VoidPendingAsync([known, unknown], Ct));

        ex.Message.ShouldContain(unknown.ToString());
        _locked.ShouldBeEmpty();
        await _unitOfWork.DidNotReceiveWithAnyArgs().SaveChangesAsync(Ct);
    }

    [Fact]
    public async Task InvalidInput_FailsBeforeAnyLock()
    {
        await Should.ThrowAsync<ArgumentOutOfRangeException>(() => Ledger().AddPendingAsync([new(Guid.CreateVersion7(), Customers[0], 0)], Ct));
        await Should.ThrowAsync<ArgumentOutOfRangeException>(() => Ledger().GrantAsync([new(Guid.CreateVersion7(), 0)], Ct));
        await Should.ThrowAsync<ArgumentOutOfRangeException>(() => Ledger().TrySpendAsync(Customers[0], Guid.CreateVersion7(), 0, Ct));

        _locked.ShouldBeEmpty();
        await _accounts.DidNotReceiveWithAnyArgs().LockForSpendAsync(default, default, Ct);
    }

    private RewardLedger Ledger() => new(_accounts, _unitOfWork, TimeProvider.System);
}
