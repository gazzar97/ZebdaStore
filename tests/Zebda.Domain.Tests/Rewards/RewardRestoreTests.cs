using Zebda.Domain.Rewards;

namespace Zebda.Domain.Tests.Rewards;

/// <summary>P5 A3a on the pure account: examples E1–E10 of the spec, and rules 1–7 where the examples do not reach.</summary>
public class RewardRestoreTests
{
    private readonly RewardLedgerHarness _ledger = new();

    private long Balance => _ledger.Account.Available;

    /// <summary>E1–E3: `expiresIn` counts from the restore, a day after the credit was earned and spent.</summary>
    [Theory]
    [InlineData(30, 30)]
    [InlineData(7, 7)]
    [InlineData(3, 7)]
    [InlineData(8, 8)]
    public void E1ToE3_KeepsTheLaterOfTheOldExpiryAndSevenDays(int expiresIn, int expected)
    {
        var a = _ledger.Earn(1000, days: expiresIn + 1);
        var order = Spend(1000);
        _ledger.Advance(TimeSpan.FromDays(1));

        _ledger.Restore(order);

        var row = _ledger.Restored(order).ShouldHaveSingleItem();
        (row.Amount, row.RemainingAmount, row.State, row.SourceType).ShouldBe((1000, 1000, RewardEntryState.Available, RewardSourceType.Order));
        row.OriginEntryId.ShouldBe(_ledger.Lot(a).Id);
        row.AvailableAt.ShouldBe(_ledger.Now);
        row.ExpiresAt.ShouldBe(_ledger.Now.AddHours(24 * expected));
        _ledger.Lot(a).RemainingAmount.ShouldBe(0);
        Balance.ShouldBe(1000);
        _ledger.ShouldHoldInvariants();
    }

    [Fact]
    public void E4_LapsedCredit_ComesBackForSevenDays_WithoutTheUnspentPart()
    {
        _ledger.Earn(1000, days: 5);
        var order = Spend(600);
        _ledger.Advance(TimeSpan.FromDays(15));

        _ledger.Restore(order);

        _ledger.Of(RewardEntryType.Expired).ShouldHaveSingleItem().Amount.ShouldBe(-400);
        Rows(order).ShouldBe([(600, 600, 7)]);
        Balance.ShouldBe(600);
        _ledger.ShouldHoldInvariants();
    }

    [Fact]
    public void E5_TwoLots_GiveOneRowEach_AndTheUnspentPartStaysWhereItWas()
    {
        var a = _ledger.Earn(500, days: 3);
        var b = _ledger.Earn(1000, days: 20);
        var order = Spend(1200);

        _ledger.Restore(order);

        Rows(order).ShouldBe([(500, 500, 7), (700, 700, 20)]);
        _ledger.Restored(order).Select(e => e.OriginEntryId).ShouldBe([_ledger.Lot(a).Id, _ledger.Lot(b).Id]);
        (_ledger.Lot(b).RemainingAmount, _ledger.Lot(b).ExpiresAt).ShouldBe((300, _ledger.Now.AddDays(20)));
        Balance.ShouldBe(1500);
        _ledger.ShouldHoldInvariants();
    }

    [Fact]
    public void E6_DebtIsRepaidFromTheRowThatExpiresFirst()
    {
        _ledger.Earn(500, days: 3);
        var b = _ledger.Earn(1000, days: 20);
        var order = Spend(1500);
        _ledger.Reverse(b);
        Balance.ShouldBe(-1000);

        _ledger.Restore(order);

        Rows(order).ShouldBe([(500, 0, 7), (1000, 500, 20)]);
        Balance.ShouldBe(500);
        _ledger.ShouldHoldInvariants();
    }

    [Fact]
    public void E7_RestoreAfterTheRewardWasReversed_OnlyRepaysTheDebt()
    {
        var a = _ledger.Earn(1000, days: 20);
        var order = Spend(1000);
        _ledger.Reverse(a);
        Balance.ShouldBe(-1000);

        _ledger.Restore(order);

        Rows(order).ShouldBe([(1000, 0, 20)]);
        Balance.ShouldBe(0);
        _ledger.TrySpend(Guid.CreateVersion7(), 1).ShouldBeFalse();
        _ledger.ShouldHoldInvariants();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void E8_RestoredCreditThatLapsed_IsNotReversedAgain(bool lapsedEarlier)
    {
        var a = _ledger.Earn(1000, days: 3);
        var order = Spend(1000);
        var b = _ledger.Earn(1000, days: 90);
        _ledger.Restore(order);
        _ledger.Advance(TimeSpan.FromDays(7));
        if (lapsedEarlier)
        {
            _ledger.AddPending(Guid.CreateVersion7(), 50);
            _ledger.Of(RewardEntryType.Expired).ShouldHaveSingleItem();
        }

        _ledger.Reverse(a);

        _ledger.Of(RewardEntryType.Expired).ShouldHaveSingleItem().SourceId.ShouldBe(_ledger.Restored(order).Single().Id);
        _ledger.Of(RewardEntryType.Reversed).ShouldHaveSingleItem().Amount.ShouldBe(0);
        _ledger.Lot(b).RemainingAmount.ShouldBe(1000);
        Balance.ShouldBe(1000);
        _ledger.ShouldHoldInvariants();
    }

    [Fact]
    public void E9_AReversalNeverTakesMoreThanTheCustomerHoldsOrHasInOrders()
    {
        var a = _ledger.Earn(1000, days: 3);
        var b = _ledger.Earn(1000, days: 90);
        var order = Spend(1000);
        _ledger.Reverse(a);
        _ledger.Lot(b).RemainingAmount.ShouldBe(0);
        _ledger.Restore(order);
        Balance.ShouldBe(1000);
        _ledger.Advance(TimeSpan.FromDays(8));

        _ledger.Reverse(b);

        Balance.ShouldBe(0);
        _ledger.Of(RewardEntryType.Reversed).Select(e => (e.SourceId, e.Amount)).ShouldBe([(a, -1000L), (b, 0L)]);
        _ledger.ShouldHoldInvariants();

        // Before the row of 0 existed, a repeat took the credit that arrived in between.
        var c = _ledger.Earn(1000, days: 90);
        var before = _ledger.Snapshot();
        _ledger.Reverse(b);
        _ledger.Snapshot().ShouldBe(before);
        _ledger.Lot(c).RemainingAmount.ShouldBe(1000);
        Balance.ShouldBe(1000);
    }

    /// <summary>
    /// The limit of rule 7 between 0 and the whole reward: only the 300 in order 2 are left to take, whether the customer has
    /// no debt yet or already owes for D (A3a Team Lead suggestion 1).
    /// </summary>
    [Theory]
    [InlineData(false, -300)]
    [InlineData(true, -800)]
    public void AReversalLimitedToPartOfTheReward_TakesOnlyThatPart_AlsoOnTopOfDebt(bool withDebt, long expectedBalance)
    {
        var a = _ledger.Earn(1000, days: 3);
        var b = _ledger.Earn(1000, days: 90);
        var order = Spend(1000);
        _ledger.Reverse(a);
        _ledger.Restore(order);
        Spend(300);
        _ledger.Advance(TimeSpan.FromDays(8));
        if (withDebt)
        {
            var d = _ledger.Earn(500);
            Spend(500);
            _ledger.Reverse(d);
            Balance.ShouldBe(-500);
        }

        _ledger.Reverse(b);

        _ledger.Of(RewardEntryType.Reversed).Single(e => e.SourceId == b).Amount.ShouldBe(-300);
        Balance.ShouldBe(expectedBalance);
        _ledger.ShouldHoldInvariants();
    }

    /// <summary>AC 11 after a reversal of 0, while another lot is due: no repeat writes anything, not even an <c>Expired</c> row.</summary>
    [Fact]
    public void AfterAReversalOfZero_EveryRepeatChangesNothing()
    {
        var a = _ledger.Earn(1000, days: 3);
        var order = Spend(1000);
        _ledger.Restore(order);
        _ledger.Advance(TimeSpan.FromDays(8));
        _ledger.Reverse(a);
        _ledger.Of(RewardEntryType.Reversed).ShouldHaveSingleItem().Amount.ShouldBe(0);
        _ledger.Earn(500, days: 1);
        _ledger.Earn(1000, days: 90);
        _ledger.Advance(TimeSpan.FromDays(2));
        var before = _ledger.Snapshot();

        _ledger.AddPending(a, 1000);
        _ledger.Grant(a);
        _ledger.Void(a);
        _ledger.Reverse(a);
        _ledger.Restore(order);
        _ledger.TrySpend(order, 1000).ShouldBeTrue();

        _ledger.Snapshot().ShouldBe(before);
    }

    /// <summary>The first restore gives at least 7 days; `expiresIn` is A's own date, counted from the second restore.</summary>
    [Theory]
    [InlineData(-3, 7)]
    [InlineData(20, 20)]
    public void E10_CreditRestoredTwice_KeepsTheFirstOrigin_AndGetsSevenDaysAgain(int expiresIn, int expected)
    {
        var a = _ledger.Earn(1000, days: expiresIn + 5);
        var first = Spend(1000);
        _ledger.Restore(first);
        var second = Spend(1000);
        _ledger.Advance(TimeSpan.FromDays(5));

        _ledger.Restore(second);

        Rows(second).ShouldBe([(1000, 1000, expected)]);
        _ledger.Restored(second).Single().OriginEntryId.ShouldBe(_ledger.Lot(a).Id);
        Balance.ShouldBe(1000);
        _ledger.ShouldHoldInvariants();

        _ledger.Reverse(a);
        Balance.ShouldBe(0);
        _ledger.ShouldHoldInvariants();
    }

    [Fact]
    public void LotsOfOneOrigin_GiveOneRow()
    {
        var a = _ledger.Earn(1000, days: 9);
        var first = Spend(400);
        _ledger.Advance(TimeSpan.FromDays(5));
        _ledger.Restore(first); // 400 in a new lot; the old one still has 600.
        var second = Spend(1000);
        _ledger.Allocations.Count(e => e.SpendEntryId == _ledger.Entries.Single(s => s.SourceId == second).Id).ShouldBe(2);
        _ledger.Advance(TimeSpan.FromDays(1));

        _ledger.Restore(second);

        Rows(second).ShouldBe([(1000, 1000, 7)]);
        _ledger.Restored(second).Single().OriginEntryId.ShouldBe(_ledger.Lot(a).Id);
        Balance.ShouldBe(1000);
        _ledger.ShouldHoldInvariants();
    }

    [Fact]
    public void Debt_WithEqualExpiry_IsRepaidFromTheLowestOriginFirst()
    {
        Guid[] rewards = [_ledger.Earn(300, days: 2), _ledger.Earn(300, days: 1)];
        var reversed = _ledger.Earn(400, days: 30);
        var order = Spend(1000);
        _ledger.Reverse(reversed);
        Balance.ShouldBe(-400);

        _ledger.Restore(order);

        var sevenDays = _ledger.Restored(order).Take(2).ToList();
        sevenDays.Select(e => e.OriginEntryId!.Value).ShouldBe(rewards.Select(r => _ledger.Lot(r).Id).Order());
        Rows(order).ShouldBe([(300, 0, 7), (300, 200, 7), (400, 400, 30)]);
        _ledger.ShouldHoldInvariants();
    }

    [Fact]
    public void Reverse_TakesRestoredCreditOfTheReward_BeforeOtherLotsThatExpireEarlier()
    {
        var a = _ledger.Earn(1000, days: 30);
        var order = Spend(700);
        var b = _ledger.Earn(500, days: 2);
        _ledger.Restore(order);

        _ledger.Reverse(a);

        _ledger.Lot(a).RemainingAmount.ShouldBe(0);
        _ledger.Restored(order).Single().RemainingAmount.ShouldBe(0);
        _ledger.Lot(b).RemainingAmount.ShouldBe(500);
        Balance.ShouldBe(500);
        _ledger.ShouldHoldInvariants();
    }

    /// <summary>AC 4 with numbers: the order spent 1000 and earned 500.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ReturnedOrder_ThatSpentAndEarnedCredit_EndsAtTheCreditFromBeforeIt(bool restoreFirst)
    {
        _ledger.Earn(1200, days: 20);
        var order = Spend(1000);
        var earned = _ledger.Earn(500, days: 90);

        if (restoreFirst)
        {
            _ledger.Restore(order);
            _ledger.Reverse(earned);
        }
        else
        {
            _ledger.Reverse(earned);
            _ledger.Restore(order);
        }

        Balance.ShouldBe(1200);
        _ledger.ShouldHoldInvariants();
    }

    [Fact]
    public void RepeatedRestore_AndAnOrderWithoutCredit_ChangeNothing_EvenWhenALotIsDue()
    {
        _ledger.Earn(1000, days: 30);
        _ledger.Earn(200, days: 40);
        var order = Spend(1000);
        _ledger.Restore(order);
        _ledger.Advance(TimeSpan.FromDays(50));
        var before = _ledger.Snapshot();

        _ledger.Restore(order);
        _ledger.Restore(Guid.CreateVersion7());

        _ledger.Snapshot().ShouldBe(before);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnOrderOfAnotherCustomer_Throws_AlsoWhenItWasRestored(bool restored)
    {
        _ledger.Earn(1000);
        var order = Spend(400);
        if (restored)
        {
            _ledger.Restore(order);
        }

        var other = RewardAccount.Open(Guid.CreateVersion7(), _ledger.Now);
        other.Load([], _ledger.Entries, _ledger.Allocations);

        Should.Throw<InvalidOperationException>(() => other.RestoreSpend(order, _ledger.Now)).Message.ShouldContain("another customer");
        other.NewEntries.ShouldBeEmpty();
    }

    [Fact]
    public void RowsThatWereNotLoaded_Throw_InsteadOfGivingAWrongAmount()
    {
        var reward = _ledger.Earn(1000);
        var order = Spend(400);
        var spend = _ledger.Of(RewardEntryType.Spent).Single();
        var account = _ledger.Account;

        account.Load([], [spend], []);
        Should.Throw<InvalidOperationException>(() => account.RestoreSpend(order, _ledger.Now)).Message.ShouldContain("add up");
        account.Load([], [spend], _ledger.Allocations);
        Should.Throw<InvalidOperationException>(() => account.RestoreSpend(order, _ledger.Now)).Message.ShouldContain("not loaded");
        account.Load([], [_ledger.Lot(reward)]);
        Should.Throw<InvalidOperationException>(() => account.Reverse(reward, _ledger.Now)).Message.ShouldContain("credit in orders");
    }

    private Guid Spend(long amount)
    {
        var order = Guid.CreateVersion7();
        _ledger.TrySpend(order, amount).ShouldBeTrue();
        return order;
    }

    /// <summary>Amount, remaining and days until expiry of the rows an order gave back.</summary>
    private List<(long Amount, long Remaining, double Days)> Rows(Guid order) =>
        [.. _ledger.Restored(order).Select(e => (e.Amount, e.RemainingAmount!.Value, (e.ExpiresAt!.Value - _ledger.Now).TotalDays))];
}
