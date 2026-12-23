using CsCheck;
using Zebda.Domain.Rewards;

namespace Zebda.Domain.Tests.Rewards;

/// <summary>
/// P5 A1, A3a and A4a: the ledger invariants after every step of random operation sequences with random time steps. Few rewards and
/// orders are used, so repeats, grant after void, reversal after spending, expiry between operations, restored credit that
/// lapses or is spent again and deductions from any kind of lot all occur.
/// </summary>
public class RewardAccountPropertyTests
{
    private const long Iterations = 2_000;
    private const int Rewards = 6;
    private const int Orders = 5;
    private const int Adjustments = 5;

    private static readonly Gen<Step[]> StepsGen =
        (from operation in Gen.Enum<Operation>()
         from target in Gen.Int[0, 29]
         from amount in Gen.Long[1, 1_000]
         from days in Gen.Frequency((1, Gen.Int[1, 10]), (1, Gen.Int[30, 90]))
         from hours in Gen.Frequency((3, Gen.Const(0)), (2, Gen.Int[1, 120]), (1, Gen.Int[169, 480]))
         select new Step(operation, target, amount, days, hours)).Array[1, 80];

    private enum Operation
    {
        AddPending,
        Grant,
        Void,
        Reverse,
        Spend,
        Restore,
        Add,
        Deduct,
        Expire,
    }

    [Fact]
    public void RandomOperations_KeepTheInvariants() => StepsGen.Sample(
        steps =>
        {
            var ledger = new RewardLedgerHarness();
            var rewards = Enumerable.Range(0, Rewards).Select(_ => Guid.CreateVersion7()).ToArray();
            var orders = Enumerable.Range(0, Orders).Select(_ => Guid.CreateVersion7()).ToArray();

            var adjustments = Enumerable.Range(0, Adjustments).Select(_ => Guid.CreateVersion7()).ToArray();

            var completed = new Dictionary<(Operation, Guid), Action>();

            foreach (var step in steps)
            {
                ledger.Advance(TimeSpan.FromHours(step.Hours));
                var source = step.Operation switch
                {
                    Operation.Spend or Operation.Restore => orders[step.Target % Orders],
                    Operation.Add or Operation.Deduct => adjustments[step.Target % Adjustments],
                    _ => rewards[step.Target % Rewards],
                };
                var expiredFirst = ledger.Copy();
                expiredFirst.Expire();

                var answer = Apply(ledger, step, source);
                ledger.ShouldHoldInvariants();

                // A4a AC 2: the daily job just before an operation changes neither its answer nor the lots it leaves.
                Apply(expiredFirst, step, source).ShouldBe(answer);
                Lots(expiredFirst).SequenceEqual(Lots(ledger)).ShouldBeTrue($"{step} leaves other lots when the job ran just before it");

                // Any second call of the same step is a repeat, or a refused spend: it must change nothing.
                var after = ledger.Snapshot();
                Apply(ledger, step, source);
                ledger.Snapshot().ShouldBe(after);

                // A3a AC 11: so must every earlier operation that was processed, however much happened since. A refused spend or
                // deduction, a restore before the spend and a call for an unknown reward were not: they may succeed later.
                if (step.Operation != Operation.Expire && ledger.Entries.Any(e => e.SourceId == source))
                {
                    completed.TryAdd((step.Operation, source), () => Apply(ledger, step, source));
                }

                foreach (var repeat in completed.Values)
                {
                    repeat();
                }

                ledger.Snapshot().ShouldBe(after);
            }

            RestoreAndReverse_GiveTheSameResultInEitherOrder(ledger);
        },
        iter: Iterations,
        threads: 1,
        print: steps => string.Join(Environment.NewLine, steps.Select(s => s.ToString())));

    /// <summary>
    /// The lots after the due ones expired: what they came from and what is left. Without row ids, which differ between copies.
    /// </summary>
    private static List<(Guid Source, Guid? Origin, long? Remaining, DateTimeOffset? ExpiresAt)> Lots(RewardLedgerHarness ledger)
    {
        var copy = ledger.Copy();
        copy.Expire();
        return [.. copy.Entries.Where(e => e.RemainingAmount is not null).Select(e => (e.SourceId, e.OriginEntryId, e.RemainingAmount, e.ExpiresAt)).Order()];
    }

    /// <summary>A3a AC 4, for every order that can be restored with every reward that can be reversed.</summary>
    private static void RestoreAndReverse_GiveTheSameResultInEitherOrder(RewardLedgerHarness ledger)
    {
        var orders = ledger.Of(RewardEntryType.Spent).Select(e => e.SourceId).Where(o => ledger.Restored(o).Count == 0).ToList();
        var rewards = ledger.Of(RewardEntryType.Earned).Where(e => e.State == RewardEntryState.Available).Select(e => e.SourceId).ToList();
        foreach (var (order, reward) in orders.SelectMany(o => rewards.Select(r => (o, r))))
        {
            var restoredFirst = ledger.Copy();
            restoredFirst.Restore(order);
            restoredFirst.Reverse(reward);
            restoredFirst.ShouldHoldInvariants();

            var reversedFirst = ledger.Copy();
            reversedFirst.Reverse(reward);
            reversedFirst.Restore(order);
            reversedFirst.ShouldHoldInvariants();

            restoredFirst.Account.Available.ShouldBe(reversedFirst.Account.Available);
            restoredFirst.Entries.Sum(e => e.RemainingAmount ?? 0).ShouldBe(reversedFirst.Entries.Sum(e => e.RemainingAmount ?? 0));
        }
    }

    private static void Restore(RewardLedgerHarness ledger, Guid order)
    {
        // A restore changes no existing row, except that a lot past its expiry is emptied.
        var existing = ledger.Entries.Where(e => !e.IsExpired(ledger.Now)).ToList();
        var before = existing.ConvertAll(e => (e.Id, e.ExpiresAt, e.RemainingAmount));
        var allocations = ledger.Allocations.Count;

        ledger.Restore(order);

        existing.ConvertAll(e => (e.Id, e.ExpiresAt, e.RemainingAmount)).ShouldBe(before);
        ledger.Allocations.Count.ShouldBe(allocations);
    }

    /// <summary>Runs the step and returns its answer, if it has one.</summary>
    private static object? Apply(RewardLedgerHarness ledger, Step step, Guid source)
    {
        switch (step.Operation)
        {
            case Operation.Spend:
                return Spend(ledger, source, step.Amount);
            case Operation.Restore:
                Restore(ledger, source);
                return null;
            case Operation.Add:
                return Adjust(ledger, source, step.Amount, step.Days);
            case Operation.Deduct:
                return Adjust(ledger, source, -step.Amount, step.Days);
            case Operation.Expire:
                ledger.Expire();
                return null;
            case Operation.AddPending:
                ledger.AddPending(source, step.Amount);
                return null;
        }

        Action operation = step.Operation switch
        {
            Operation.Grant => () => ledger.Grant(source, step.Days),
            Operation.Void => () => ledger.Void(source),
            _ => () => Reverse(ledger, source),
        };
        if (ledger.Entries.Any(e => e.SourceId == source))
        {
            operation();
        }
        else
        {
            Should.Throw<InvalidOperationException>(operation);
        }

        return null;
    }

    private static void Reverse(RewardLedgerHarness ledger, Guid reward)
    {
        var isFirst = ledger.Lot(reward).State == RewardEntryState.Available && !ledger.Of(RewardEntryType.Reversed).Any(e => e.SourceId == reward);
        ledger.Reverse(reward);
        if (isFirst)
        {
            // A4a AC 2: never credit that already expired or was deducted.
            var taken = -ledger.Of(RewardEntryType.Reversed).Single(e => e.SourceId == reward).Amount;
            taken.ShouldBeInRange(0, ledger.Lot(reward).Amount - ledger.ExpiredOrDeductedOf(reward));
        }
    }

    private static RewardAdjustmentOutcome Adjust(RewardLedgerHarness ledger, Guid key, long amount, int days)
    {
        var earlier = ledger.Of(RewardEntryType.Adjustment).SingleOrDefault(e => e.SourceId == key);
        var (spendable, debt) = (ledger.Spendable, Math.Max(0, -ledger.Account.Available));
        var expected = earlier is not null
            ? earlier.Amount == amount ? RewardAdjustmentOutcome.AlreadyApplied : RewardAdjustmentOutcome.KeyConflict
            : spendable + amount < 0 ? RewardAdjustmentOutcome.InsufficientCredit : RewardAdjustmentOutcome.Applied;

        ledger.Adjust(key, amount, days).ShouldBe(expected);

        if (expected == RewardAdjustmentOutcome.Applied)
        {
            ledger.Account.Available.ShouldBe(spendable - debt + amount);
        }

        return expected;
    }

    private static bool Spend(RewardLedgerHarness ledger, Guid order, long amount)
    {
        if (ledger.Of(RewardEntryType.Spent).SingleOrDefault(e => e.SourceId == order) is { } earlier)
        {
            ledger.TrySpend(order, -earlier.Amount).ShouldBeTrue();
            return true;
        }

        var isCovered = ledger.Spendable >= amount;
        ledger.TrySpend(order, amount).ShouldBe(isCovered);
        return isCovered;
    }

    private sealed record Step(Operation Operation, int Target, long Amount, int Days, int Hours);
}
