using Zebda.Domain.Rewards;

namespace Zebda.Domain.Tests.Rewards;

/// <summary>P5 A1 rules 2–9 and AC 2–9 on the pure account.</summary>
public class RewardAccountTests
{
    private readonly RewardLedgerHarness _ledger = new();

    private long Balance => _ledger.Account.Available;

    [Fact]
    public void AddPending_IsNotSpendable_AndHasNoExpiry()
    {
        var reward = Guid.CreateVersion7();

        _ledger.AddPending(reward, 2000);

        var entry = _ledger.Entries.ShouldHaveSingleItem();
        entry.EntryType.ShouldBe(RewardEntryType.Earned);
        entry.State.ShouldBe(RewardEntryState.Pending);
        entry.RemainingAmount.ShouldBeNull();
        entry.ExpiresAt.ShouldBeNull();
        entry.AvailableAt.ShouldBeNull();
        _ledger.Account.Pending.ShouldBe(2000);
        Balance.ShouldBe(0);
        _ledger.TrySpend(Guid.CreateVersion7(), 1).ShouldBeFalse();
        _ledger.ShouldHoldInvariants();
    }

    [Fact]
    public void Grant_MakesPendingAvailable_AndExpiresExactlyAfterTheGivenDays()
    {
        var reward = Guid.CreateVersion7();
        _ledger.AddPending(reward, 2000);
        _ledger.Advance(TimeSpan.FromDays(3));

        _ledger.Grant(reward, 90);

        Balance.ShouldBe(2000);
        _ledger.Account.Pending.ShouldBe(0);
        var lot = _ledger.Entries.ShouldHaveSingleItem();
        lot.AvailableAt.ShouldBe(_ledger.Now);
        lot.ExpiresAt.ShouldBe(_ledger.Now.AddDays(90));
        lot.RemainingAmount.ShouldBe(2000);
        _ledger.ShouldHoldInvariants();
    }

    [Fact]
    public void Spend_UsesTheLotThatExpiresFirst_AndRecordsEachLot()
    {
        var late = _ledger.Earn(1000, days: 30);
        var early = _ledger.Earn(500, days: 5);

        _ledger.TrySpend(Guid.CreateVersion7(), 700).ShouldBeTrue();

        _ledger.Lot(early).RemainingAmount.ShouldBe(0);
        _ledger.Lot(late).RemainingAmount.ShouldBe(800);
        _ledger.Allocations.Select(a => (a.LotEntryId, a.Amount)).ShouldBe([(_ledger.Lot(early).Id, 500L), (_ledger.Lot(late).Id, 200L)]);
        Balance.ShouldBe(800);
        _ledger.ShouldHoldInvariants();
    }

    [Fact]
    public void Spend_WithEqualExpiry_UsesTheEarlierAvailableLot_ThenTheLowerId()
    {
        // Both expire at the same instant; the second became available a day later.
        var older = _ledger.Earn(100, days: 11);
        _ledger.Advance(TimeSpan.FromDays(1));
        var newer = _ledger.Earn(100, days: 10);
        var twin = _ledger.Earn(100, days: 10);
        Guid[] twins = [_ledger.Lot(newer).Id, _ledger.Lot(twin).Id];

        _ledger.TrySpend(Guid.CreateVersion7(), 250).ShouldBeTrue();

        _ledger.Allocations.Select(a => a.LotEntryId).ShouldBe([_ledger.Lot(older).Id, twins.Min(), twins.Max()]);
    }

    [Fact]
    public void Spend_MoreThanTheOpenLots_ReturnsFalse_AndChangesNothing()
    {
        _ledger.Earn(800);
        var before = _ledger.Snapshot();

        _ledger.TrySpend(Guid.CreateVersion7(), 801).ShouldBeFalse();

        _ledger.Snapshot().ShouldBe(before);
        _ledger.TrySpend(Guid.CreateVersion7(), 800).ShouldBeTrue();
        Balance.ShouldBe(0);
    }

    [Fact]
    public void Spend_SkipsAnExpiredLot_AndWritesItsExpiredRow()
    {
        var expiring = _ledger.Earn(500, days: 5);
        _ledger.Earn(1000, days: 30);
        _ledger.Advance(TimeSpan.FromDays(5)); // Exactly at expires_at: no longer spendable.

        _ledger.TrySpend(Guid.CreateVersion7(), 1000).ShouldBeTrue();

        var expired = _ledger.Of(RewardEntryType.Expired).ShouldHaveSingleItem();
        expired.Amount.ShouldBe(-500);
        expired.State.ShouldBe(RewardEntryState.Available);
        expired.SourceType.ShouldBe(RewardSourceType.LedgerEntry);
        expired.SourceId.ShouldBe(_ledger.Lot(expiring).Id);
        _ledger.Lot(expiring).RemainingAmount.ShouldBe(0);
        _ledger.Allocations.ShouldHaveSingleItem().Amount.ShouldBe(1000);
        Balance.ShouldBe(0);
        _ledger.ShouldHoldInvariants();
    }

    [Fact]
    public void Spend_WhenOnlyExpiredCreditWouldCoverIt_ReturnsFalse_AndWritesNothing()
    {
        _ledger.Earn(500, days: 5);
        _ledger.Advance(TimeSpan.FromDays(5) - TimeSpan.FromTicks(1));
        var before = _ledger.Snapshot();
        _ledger.Advance(TimeSpan.FromTicks(1));

        _ledger.TrySpend(Guid.CreateVersion7(), 1).ShouldBeFalse();

        _ledger.Snapshot().ShouldBe(before);
    }

    [Theory]
    [InlineData("AddPending")]
    [InlineData("Grant")]
    [InlineData("Void")]
    [InlineData("Reverse")]
    public void EveryWrite_ExpiresDueLotsFirst(string operation)
    {
        _ledger.Earn(500, days: 5);
        var partlyUsed = _ledger.Earn(300, days: 6);
        _ledger.TrySpend(Guid.CreateVersion7(), 600).ShouldBeTrue();
        var pending = Guid.CreateVersion7();
        _ledger.AddPending(pending, 50);
        var other = _ledger.Earn(70, days: 90);
        _ledger.Advance(TimeSpan.FromDays(6));

        switch (operation)
        {
            case "AddPending": _ledger.AddPending(Guid.CreateVersion7(), 10); break;
            case "Grant": _ledger.Grant(pending); break;
            case "Void": _ledger.Void(pending); break;
            default: _ledger.Reverse(other); break;
        }

        var expired = _ledger.Of(RewardEntryType.Expired).ShouldHaveSingleItem();
        expired.Amount.ShouldBe(-200);
        expired.SourceId.ShouldBe(_ledger.Lot(partlyUsed).Id);
        _ledger.ShouldHoldInvariants();
    }

    [Fact]
    public void Void_AppendsAPendingReversal_AndPendingReturnsToItsOldValue()
    {
        _ledger.AddPending(Guid.CreateVersion7(), 300);
        var reward = Guid.CreateVersion7();
        _ledger.AddPending(reward, 2000);

        _ledger.Void(reward);

        _ledger.Account.Pending.ShouldBe(300);
        var reversed = _ledger.Of(RewardEntryType.Reversed).ShouldHaveSingleItem();
        reversed.Amount.ShouldBe(-2000);
        reversed.State.ShouldBe(RewardEntryState.Pending);
        reversed.AvailableAt.ShouldBeNull();
        Balance.ShouldBe(0);
        _ledger.ShouldHoldInvariants();
    }

    [Fact]
    public void Reverse_OfSpentCredit_LeavesDebt_ThatALaterGrantRepaysFirst()
    {
        var spent = _ledger.Earn(1000);
        _ledger.TrySpend(Guid.CreateVersion7(), 1000).ShouldBeTrue();

        _ledger.Reverse(spent);
        Balance.ShouldBe(-1000);
        _ledger.ShouldHoldInvariants();

        var later = _ledger.Earn(1500);
        Balance.ShouldBe(500);
        _ledger.Lot(later).RemainingAmount.ShouldBe(500);
        _ledger.ShouldHoldInvariants();
    }

    [Fact]
    public void Grant_SmallerThanTheDebt_LeavesAnEmptyLot()
    {
        var spent = _ledger.Earn(1000);
        _ledger.TrySpend(Guid.CreateVersion7(), 1000).ShouldBeTrue();
        _ledger.Reverse(spent);

        var later = _ledger.Earn(400);

        Balance.ShouldBe(-600);
        _ledger.Lot(later).RemainingAmount.ShouldBe(0);
        _ledger.TrySpend(Guid.CreateVersion7(), 1).ShouldBeFalse();
        _ledger.ShouldHoldInvariants();
    }

    [Fact]
    public void Reverse_WhenTheOwnLotIsSpent_TakesFromTheOtherLot_WithoutDebt()
    {
        var a = _ledger.Earn(1000, days: 5);
        var b = _ledger.Earn(1000, days: 30);
        _ledger.TrySpend(Guid.CreateVersion7(), 1000).ShouldBeTrue();
        _ledger.Lot(b).RemainingAmount.ShouldBe(1000);

        _ledger.Reverse(a);

        Balance.ShouldBe(0);
        _ledger.Lot(b).RemainingAmount.ShouldBe(0);
        _ledger.ShouldHoldInvariants();
    }

    [Fact]
    public void Reverse_OfAnUnspentLot_LeavesALotThatExpiresEarlier()
    {
        var earlier = _ledger.Earn(200, days: 3);
        var own = _ledger.Earn(1000, days: 30);

        _ledger.Reverse(own);

        _ledger.Lot(own).RemainingAmount.ShouldBe(0);
        _ledger.Lot(earlier).RemainingAmount.ShouldBe(200);
        Balance.ShouldBe(200);
        _ledger.ShouldHoldInvariants();
    }

    [Fact]
    public void Reverse_TakesFromTheOwnLotFirst_ThenInSpendOrder()
    {
        var last = _ledger.Earn(400, days: 40);
        var first = _ledger.Earn(400, days: 3);
        var own = _ledger.Earn(1000, days: 30);
        _ledger.TrySpend(Guid.CreateVersion7(), 500).ShouldBeTrue(); // 400 of first, 100 of own.
        var refill = _ledger.Earn(50, days: 2);

        _ledger.Reverse(own);

        _ledger.Lot(first).RemainingAmount.ShouldBe(0);
        _ledger.Lot(own).RemainingAmount.ShouldBe(0);
        _ledger.Lot(refill).RemainingAmount.ShouldBe(0);
        _ledger.Lot(last).RemainingAmount.ShouldBe(350);
        Balance.ShouldBe(350);
        _ledger.ShouldHoldInvariants();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Reverse_OfCreditThatExpiredUnused_TakesNothingBack(bool expiredEarlier)
    {
        var reward = _ledger.Earn(1000, days: 5);
        _ledger.Advance(TimeSpan.FromDays(5));
        if (expiredEarlier)
        {
            // Any other write stores the Expired row; otherwise the lot falls due inside the reversal.
            _ledger.AddPending(Guid.CreateVersion7(), 50);
            _ledger.Of(RewardEntryType.Expired).ShouldHaveSingleItem();
        }

        _ledger.Reverse(reward);

        Balance.ShouldBe(0);
        _ledger.Of(RewardEntryType.Reversed).ShouldHaveSingleItem().Amount.ShouldBe(0);
        _ledger.Of(RewardEntryType.Expired).ShouldHaveSingleItem().Amount.ShouldBe(-1000);
        _ledger.ShouldHoldInvariants();
        var before = _ledger.Snapshot();
        _ledger.Advance(TimeSpan.FromDays(1));
        _ledger.Reverse(reward);
        _ledger.Snapshot().ShouldBe(before);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Reverse_OfPartlySpentThenExpiredCredit_TakesBackOnlyTheSpentPart(bool expiredEarlier)
    {
        var reward = _ledger.Earn(1000, days: 5);
        _ledger.TrySpend(Guid.CreateVersion7(), 600).ShouldBeTrue();
        _ledger.Advance(TimeSpan.FromDays(5));
        if (expiredEarlier)
        {
            _ledger.AddPending(Guid.CreateVersion7(), 50);
        }

        _ledger.Reverse(reward);

        _ledger.Of(RewardEntryType.Expired).ShouldHaveSingleItem().Amount.ShouldBe(-400);
        _ledger.Of(RewardEntryType.Reversed).ShouldHaveSingleItem().Amount.ShouldBe(-600);
        Balance.ShouldBe(-600);
        _ledger.ShouldHoldInvariants();
        var before = _ledger.Snapshot();
        _ledger.Reverse(reward);
        _ledger.Snapshot().ShouldBe(before);
    }

    [Fact]
    public void Reverse_OfPartlySpentThenExpiredCredit_TakesTheSpentPartFromAnotherLot()
    {
        var reward = _ledger.Earn(1000, days: 5);
        var other = _ledger.Earn(1000, days: 30);
        _ledger.TrySpend(Guid.CreateVersion7(), 600).ShouldBeTrue();
        _ledger.Advance(TimeSpan.FromDays(5));

        _ledger.Reverse(reward);

        _ledger.Of(RewardEntryType.Reversed).ShouldHaveSingleItem().Amount.ShouldBe(-600);
        _ledger.Lot(other).RemainingAmount.ShouldBe(400);
        Balance.ShouldBe(400);
        _ledger.ShouldHoldInvariants();
    }

    [Fact]
    public void Reverse_OfPendingCredit_ActsAsVoid()
    {
        var reward = Guid.CreateVersion7();
        _ledger.AddPending(reward, 1000);

        _ledger.Reverse(reward);

        _ledger.Of(RewardEntryType.Reversed).ShouldHaveSingleItem().State.ShouldBe(RewardEntryState.Pending);
        Balance.ShouldBe(0);
        _ledger.Account.Pending.ShouldBe(0);
        _ledger.ShouldHoldInvariants();
    }

    [Fact]
    public void Repeats_ChangeNothing_EvenWhenALotIsDue()
    {
        var reward = Guid.CreateVersion7();
        var voided = Guid.CreateVersion7();
        var reversed = _ledger.Earn(200);
        var order = Guid.CreateVersion7();
        _ledger.AddPending(reward, 1000);
        _ledger.Grant(reward, 5);
        _ledger.AddPending(voided, 300);
        _ledger.Void(voided);
        _ledger.Reverse(reversed);
        _ledger.TrySpend(order, 400).ShouldBeTrue();
        _ledger.Advance(TimeSpan.FromDays(6));
        var before = _ledger.Snapshot();

        _ledger.AddPending(reward, 1000);
        _ledger.Grant(reward, 30);
        _ledger.Void(voided);
        _ledger.Reverse(voided);
        _ledger.Reverse(reversed);
        _ledger.TrySpend(order, 400).ShouldBeTrue();

        _ledger.Snapshot().ShouldBe(before);
    }

    [Fact]
    public void GrantAfterVoid_AndVoidAfterGrant_ChangeNothing()
    {
        var voided = Guid.CreateVersion7();
        _ledger.AddPending(voided, 1000);
        _ledger.Void(voided);
        var granted = _ledger.Earn(500);
        var before = _ledger.Snapshot();

        _ledger.Grant(voided);
        _ledger.Void(granted);

        _ledger.Snapshot().ShouldBe(before);
        Balance.ShouldBe(500);
        _ledger.ShouldHoldInvariants();
    }

    [Fact]
    public void Spend_RepeatedWithAnotherAmount_Throws()
    {
        _ledger.Earn(1000);
        var order = Guid.CreateVersion7();
        _ledger.TrySpend(order, 400).ShouldBeTrue();

        Should.Throw<InvalidOperationException>(() => _ledger.TrySpend(order, 401));

        Balance.ShouldBe(600);
    }

    [Fact]
    public void ASourceOfAnotherCustomer_Throws()
    {
        var reward = _ledger.Earn(1000);
        var order = Guid.CreateVersion7();
        _ledger.TrySpend(order, 400).ShouldBeTrue();
        var other = RewardAccount.Open(Guid.CreateVersion7(), _ledger.Now);
        other.Load([], _ledger.Entries);

        Should.Throw<InvalidOperationException>(() => other.AddPending(reward, 1000, _ledger.Now));
        Should.Throw<InvalidOperationException>(() => other.TrySpend(order, 400, _ledger.Now));
    }

    [Fact]
    public void UnknownReward_Throws()
    {
        var unknown = Guid.CreateVersion7();

        Should.Throw<InvalidOperationException>(() => _ledger.Grant(unknown));
        Should.Throw<InvalidOperationException>(() => _ledger.Void(unknown));
        Should.Throw<InvalidOperationException>(() => _ledger.Reverse(unknown));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void NonPositiveInput_Throws(int value)
    {
        var reward = _ledger.Earn(1000);

        Should.Throw<ArgumentOutOfRangeException>(() => _ledger.AddPending(Guid.CreateVersion7(), value));
        Should.Throw<ArgumentOutOfRangeException>(() => _ledger.TrySpend(Guid.CreateVersion7(), value));
        Should.Throw<ArgumentOutOfRangeException>(() => _ledger.Grant(reward, value));
    }

    [Fact]
    public void Overflow_Throws()
    {
        _ledger.AddPending(Guid.CreateVersion7(), long.MaxValue);

        Should.Throw<OverflowException>(() => _ledger.AddPending(Guid.CreateVersion7(), 1));
    }
}
