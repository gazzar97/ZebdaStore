using Zebda.Domain.Rewards;

namespace Zebda.Domain.Tests.Rewards;

/// <summary>P5 A4a on the pure account: examples 1–11 of the spec, and the rules where the examples do not reach.</summary>
public class RewardAdjustmentTests
{
    private readonly RewardLedgerHarness _ledger = new();

    private long Balance => _ledger.Account.Available;

    [Fact]
    public void Example1And2_AnAdditionKeepsTheExpiryOfItsMoment()
    {
        var first = _ledger.Add(1000, days: 90);

        var row = _ledger.Adjustment(first);
        (row.Amount, row.RemainingAmount, row.State, row.SourceType).ShouldBe((1000, 1000, RewardEntryState.Available, RewardSourceType.Admin));
        (row.AvailableAt, row.ExpiresAt, row.CreatedAt).ShouldBe((_ledger.Now, _ledger.Now.AddHours(90 * 24), _ledger.Now));
        (row.Reason, row.CreatedByAdminId, row.OriginEntryId).ShouldBe(("تعويض", RewardLedgerHarness.AdminId, null));
        Balance.ShouldBe(1000);

        var second = _ledger.Add(500, days: 30);

        _ledger.Adjustment(second).ExpiresAt.ShouldBe(_ledger.Now.AddDays(30));
        _ledger.Adjustment(first).ExpiresAt.ShouldBe(_ledger.Now.AddDays(90));
        Balance.ShouldBe(1500);
        _ledger.ShouldHoldInvariants();
    }

    [Fact]
    public void Example3_AnAdditionRepaysDebtFirst()
    {
        MakeDebt(1000);

        var key = _ledger.Add(1500);

        (_ledger.Adjustment(key).Amount, _ledger.Adjustment(key).RemainingAmount).ShouldBe((1500, 500));
        Balance.ShouldBe(500);
        _ledger.ShouldHoldInvariants();
    }

    [Fact]
    public void Example4_CreditThatOnlyRepaidDebt_NeverExpires()
    {
        MakeDebt(1000);
        var key = _ledger.Add(600);
        _ledger.Advance(TimeSpan.FromDays(100));
        var before = _ledger.Snapshot();

        _ledger.Expire();

        _ledger.Snapshot().ShouldBe(before);
        _ledger.Adjustment(key).RemainingAmount.ShouldBe(0);
        _ledger.Adjustment(key).ExpiresAt.ShouldNotBeNull();
        Balance.ShouldBe(-400);
        _ledger.ShouldHoldInvariants();
    }

    [Fact]
    public void Example5_ADeductionTakesTheCreditThatExpiresFirst_WithAnAllocationForEachLot()
    {
        var b = _ledger.Earn(500, days: 90);
        var a = _ledger.Earn(1000, days: 10);

        var key = Deduct(1200);

        var row = _ledger.Adjustment(key);
        (row.Amount, row.RemainingAmount, row.ExpiresAt, row.AvailableAt).ShouldBe((-1200, null, null, _ledger.Now));
        _ledger.Allocations.Select(x => (x.SpendEntryId, x.LotEntryId, x.Amount)).ShouldBe([(row.Id, _ledger.Lot(a).Id, 1000), (row.Id, _ledger.Lot(b).Id, 200)]);
        (_ledger.Lot(a).RemainingAmount, _ledger.Lot(b).RemainingAmount).ShouldBe((0, 300));
        Balance.ShouldBe(300);
        _ledger.ShouldHoldInvariants();
    }

    [Theory]
    [InlineData(801, 0)]
    [InlineData(1, 90)] // The only lot is due, and no job has run.
    public void Example6_MoreThanTheSpendableCredit_IsRefused_AndWritesNothing(long amount, int daysLater)
    {
        _ledger.Earn(800, days: 90);
        _ledger.Advance(TimeSpan.FromDays(daysLater));
        var before = _ledger.Snapshot();

        _ledger.Adjust(Guid.CreateVersion7(), -amount).ShouldBe(RewardAdjustmentOutcome.InsufficientCredit);

        _ledger.Snapshot().ShouldBe(before);
    }

    [Fact]
    public void ExactlyTheSpendableCredit_CanBeDeducted_AndADueLotIsExpiredFirst()
    {
        _ledger.Earn(300, days: 5);
        _ledger.Earn(800, days: 90);
        _ledger.Advance(TimeSpan.FromDays(5));

        Deduct(800);

        _ledger.Of(RewardEntryType.Expired).ShouldHaveSingleItem().Amount.ShouldBe(-300);
        Balance.ShouldBe(0);
        _ledger.ShouldHoldInvariants();
    }

    [Fact]
    public void InDebt_NothingCanBeDeducted()
    {
        MakeDebt(1000);
        var before = _ledger.Snapshot();

        _ledger.Adjust(Guid.CreateVersion7(), -1).ShouldBe(RewardAdjustmentOutcome.InsufficientCredit);

        _ledger.Snapshot().ShouldBe(before);
    }

    [Theory]
    [InlineData(1000, 0)]
    [InlineData(400, -600)]
    public void Example7And8_AReversalDoesNotTakeDeductedCreditAgain(long deducted, long reversed)
    {
        var a = _ledger.Earn(1000, days: 30);
        var b = _ledger.Earn(500, days: 90);
        Deduct(deducted);

        _ledger.Reverse(a);

        _ledger.Of(RewardEntryType.Reversed).ShouldHaveSingleItem().Amount.ShouldBe(reversed);
        _ledger.Lot(b).RemainingAmount.ShouldBe(500);
        Balance.ShouldBe(500);
        _ledger.ShouldHoldInvariants();
    }

    [Fact]
    public void Example9_ADeductionFromRestoredCredit_CountsForItsReward()
    {
        var a = _ledger.Earn(1000, days: 30);
        var order = Spend(1000);
        _ledger.Restore(order);
        _ledger.Earn(500, days: 90);

        Deduct(1000);
        _ledger.Restored(order).Single().RemainingAmount.ShouldBe(0);
        _ledger.Reverse(a);

        _ledger.Of(RewardEntryType.Reversed).ShouldHaveSingleItem().Amount.ShouldBe(0);
        Balance.ShouldBe(500);
        _ledger.ShouldHoldInvariants();
    }

    /// <summary>Of A's 1000: 200 deducted, 300 spent, 500 expired. Only the 300 are left to take, and they become debt.</summary>
    [Fact]
    public void AReversal_CountsDeductedAndExpiredCredit_AndLeavesSpentCreditAsDebt()
    {
        var a = _ledger.Earn(1000, days: 30);
        Deduct(200);
        Spend(300);
        _ledger.Advance(TimeSpan.FromDays(30));

        _ledger.Reverse(a);

        _ledger.Of(RewardEntryType.Expired).ShouldHaveSingleItem().Amount.ShouldBe(-500);
        _ledger.Of(RewardEntryType.Reversed).ShouldHaveSingleItem().Amount.ShouldBe(-300);
        Balance.ShouldBe(-300);
        _ledger.ShouldHoldInvariants();
    }

    /// <summary>A deduction from another reward's lot is not A's: A is taken back in full.</summary>
    [Fact]
    public void ADeductionFromAnotherReward_DoesNotReduceTheReversal()
    {
        _ledger.Earn(500, days: 10);
        var a = _ledger.Earn(1000, days: 30);
        Deduct(500);

        _ledger.Reverse(a);

        _ledger.Of(RewardEntryType.Reversed).ShouldHaveSingleItem().Amount.ShouldBe(-1000);
        Balance.ShouldBe(0);
        _ledger.ShouldHoldInvariants();
    }

    [Fact]
    public void Example10_SpentAdditionThatComesBack_HasTheAdditionAsOrigin_AndSevenDays()
    {
        var key = _ledger.Add(1000);
        _ledger.Advance(TimeSpan.FromDays(85));
        var order = Spend(1000);
        _ledger.Advance(TimeSpan.FromDays(15));

        _ledger.Restore(order);

        var row = _ledger.Restored(order).ShouldHaveSingleItem();
        (row.Amount, row.RemainingAmount, row.OriginEntryId).ShouldBe((1000, 1000, _ledger.Adjustment(key).Id));
        row.ExpiresAt.ShouldBe(RewardLedgerHarness.Start.AddDays(107));
        Balance.ShouldBe(1000);
        _ledger.ShouldHoldInvariants();
    }

    [Fact]
    public void Example11_AfterDebtWasCleared_TheCancelledOrderStillGivesItsCreditBack()
    {
        var a = _ledger.Earn(1000);
        var order = Spend(1000);
        _ledger.Reverse(a);
        Balance.ShouldBe(-1000);
        _ledger.Add(1000);
        Balance.ShouldBe(0);

        _ledger.Restore(order);

        Balance.ShouldBe(1000);
        _ledger.ShouldHoldInvariants();
    }

    /// <summary>Rule 7: later, after other operations and with a due lot, the same adjustment changes nothing and anything else is a conflict.</summary>
    [Theory]
    [InlineData(700)]
    [InlineData(-700)]
    public void ARepeatedKey_ChangesNothing(long amount)
    {
        var other = Guid.CreateVersion7();
        _ledger.Earn(1000, days: 5);
        var key = Guid.CreateVersion7();
        _ledger.Adjust(key, amount).ShouldBe(RewardAdjustmentOutcome.Applied);
        Spend(300);
        _ledger.Earn(1000, days: 90);
        _ledger.Advance(TimeSpan.FromDays(6));
        var before = _ledger.Snapshot();

        _ledger.Adjust(key, amount, days: 30).ShouldBe(RewardAdjustmentOutcome.AlreadyApplied);
        _ledger.Adjust(key, amount + 1).ShouldBe(RewardAdjustmentOutcome.KeyConflict);
        _ledger.Adjust(key, -amount).ShouldBe(RewardAdjustmentOutcome.KeyConflict);
        _ledger.Adjust(key, amount, reason: "سبب آخر").ShouldBe(RewardAdjustmentOutcome.KeyConflict);
        _ledger.Adjust(key, amount, admin: other).ShouldBe(RewardAdjustmentOutcome.KeyConflict);

        _ledger.Snapshot().ShouldBe(before);
    }

    [Fact]
    public void AKeyOfAnotherCustomer_IsAConflict_AlsoWhenTheCreditWouldNotCoverIt()
    {
        var key = _ledger.Add(500);
        var other = RewardAccount.Open(Guid.CreateVersion7(), _ledger.Now);

        foreach (var amount in new[] { 500, -500 })
        {
            other.Load([], [_ledger.Adjustment(key)]);

            other.Adjust(key, amount, "تعويض", RewardLedgerHarness.AdminId, 90, _ledger.Now).ShouldBe(new RewardAdjustment(RewardAdjustmentOutcome.KeyConflict, null));

            other.NewEntries.ShouldBeEmpty();
        }
    }

    [Fact]
    public void Expire_WritesOneRowPerDueLot_Once()
    {
        _ledger.Earn(500, days: 5);
        _ledger.Add(300, days: 6);
        _ledger.Earn(1000, days: 7);
        Spend(100);
        _ledger.Advance(TimeSpan.FromDays(6));

        _ledger.Expire();
        var once = _ledger.Snapshot();
        _ledger.Expire();

        _ledger.Snapshot().ShouldBe(once);
        _ledger.Of(RewardEntryType.Expired).Select(e => e.Amount).ShouldBe([-400, -300]);
        Balance.ShouldBe(1000);
        _ledger.ShouldHoldInvariants();
    }

    [Fact]
    public void InvalidArguments_Throw()
    {
        var account = _ledger.Account;
        account.Load([], []);
        var (key, admin, now) = (Guid.CreateVersion7(), Guid.CreateVersion7(), _ledger.Now);

        Should.Throw<ArgumentOutOfRangeException>(() => account.Adjust(key, 0, "سبب", admin, 90, now));
        Should.Throw<ArgumentException>(() => account.Adjust(key, 5, " ", admin, 90, now));
        Should.Throw<ArgumentOutOfRangeException>(() => account.Adjust(key, 5, "سبب", admin, 0, now));
        Should.Throw<OverflowException>(() => account.Adjust(key, long.MinValue, "سبب", admin, 90, now));
        account.NewEntries.ShouldBeEmpty();
    }

    [Fact]
    public void Reverse_WithoutTheDeductionsLoaded_Throws()
    {
        var a = _ledger.Earn(1000);
        _ledger.Account.Load([_ledger.Lot(a)], [_ledger.Lot(a)], creditInOrders: 0);

        Should.Throw<InvalidOperationException>(() => _ledger.Account.Reverse(a, _ledger.Now)).Message.ShouldContain("deductions");
    }

    private Guid Deduct(long amount)
    {
        var key = Guid.CreateVersion7();
        _ledger.Adjust(key, -amount).ShouldBe(RewardAdjustmentOutcome.Applied);
        return key;
    }

    private Guid Spend(long amount)
    {
        var order = Guid.CreateVersion7();
        _ledger.TrySpend(order, amount).ShouldBeTrue();
        return order;
    }

    private void MakeDebt(long amount)
    {
        var reward = _ledger.Earn(amount);
        Spend(amount);
        _ledger.Reverse(reward);
        Balance.ShouldBe(-amount);
    }
}
