using System.Reflection;
using Zebda.Domain.Rewards;

namespace Zebda.Domain.Tests.Rewards;

/// <summary>
/// An in-memory ledger of one customer. Like the repository, it loads only what the operation needs before each one, and keeps
/// what the operation appended.
/// </summary>
internal sealed class RewardLedgerHarness
{
    public static readonly DateTimeOffset Start = new(2026, 12, 22, 10, 0, 0, TimeSpan.Zero);

    public DateTimeOffset Now { get; private set; } = Start;

    public Guid CustomerId { get; private init; } = Guid.CreateVersion7();

    public RewardAccount Account { get; private init; }

    public List<RewardLedgerEntry> Entries { get; private init; } = [];

    public List<RewardSpendAllocation> Allocations { get; private init; } = [];

    public RewardLedgerHarness() => Account = RewardAccount.Open(CustomerId, Now);

    public void Advance(TimeSpan time) => Now += time;

    public void AddPending(Guid reward, long amount) => Run(reward, a => a.AddPending(reward, amount, Now));

    public void Grant(Guid reward, int days = 90) => Run(reward, a => a.Grant(reward, days, Now));

    public void Void(Guid reward) => Run(reward, a => a.VoidPending(reward, Now));

    public void Reverse(Guid reward) => Run(reward, a => a.Reverse(reward, Now));

    public void Restore(Guid order)
    {
        var rows = Entries.Where(e => e.SourceId == order).ToList();
        var allocations = Allocations.Where(a => rows.Exists(e => e.Id == a.SpendEntryId)).ToList();
        var paidFrom = Entries.Where(e => allocations.Exists(a => a.LotEntryId == e.Id));
        Run([.. rows, .. paidFrom], a => a.RestoreSpend(order, Now), allocations);
    }

    public static Guid AdminId { get; } = Guid.CreateVersion7();

    /// <summary>An addition or deduction by an admin; <paramref name="days"/> is the setting at that moment.</summary>
    public RewardAdjustmentOutcome Adjust(Guid key, long amount, int days = 90, string reason = "تعويض", Guid? admin = null)
    {
        RewardAdjustment? result = null;
        Run(key, a => result = a.Adjust(key, amount, reason, admin ?? AdminId, days, Now));
        (result!.Entry is not null).ShouldBe(result.Outcome is RewardAdjustmentOutcome.Applied or RewardAdjustmentOutcome.AlreadyApplied);
        if (result.Entry is { } entry)
        {
            entry.ShouldBeSameAs(Adjustment(key));
        }

        return result.Outcome;
    }

    /// <summary>An addition with a new key; returns the key.</summary>
    public Guid Add(long amount, int days = 90)
    {
        var key = Guid.CreateVersion7();
        Adjust(key, amount, days).ShouldBe(RewardAdjustmentOutcome.Applied);
        return key;
    }

    /// <summary>What the daily job does.</summary>
    public void Expire() => Run([], a => a.ExpireDue(Now));

    public long Spendable => Entries.Where(e => !e.IsExpired(Now)).Sum(e => e.RemainingAmount ?? 0);

    public RewardLedgerEntry Adjustment(Guid key) => Entries.Single(e => e.SourceId == key && e.EntryType == RewardEntryType.Adjustment);

    /// <summary>What expired and what admins deducted of a reward's credit, from its own lot and from every lot restored from it.</summary>
    public long ExpiredOrDeductedOf(Guid reward)
    {
        var origin = Lot(reward).Id;
        var family = Entries.Where(e => e.Id == origin || e.OriginEntryId == origin).Select(e => e.Id).ToHashSet();
        return -Of(RewardEntryType.Expired).Where(e => family.Contains(e.SourceId)).Sum(e => e.Amount) + DeductionsFrom(family).Sum(a => a.Amount);
    }

    public bool TrySpend(Guid order, long amount)
    {
        var result = false;
        Run(order, a => result = a.TrySpend(order, amount, Now));
        return result;
    }

    /// <summary>Pending and granted at once; returns the reward id.</summary>
    public Guid Earn(long amount, int days = 90)
    {
        var reward = Guid.CreateVersion7();
        AddPending(reward, amount);
        Grant(reward, days);
        return reward;
    }

    public RewardLedgerEntry Lot(Guid reward) => Entries.Single(e => e.SourceId == reward && e.EntryType == RewardEntryType.Earned);

    /// <summary>The credit an order gave back, in the order it was written.</summary>
    public List<RewardLedgerEntry> Restored(Guid order) =>
        [.. Entries.Where(e => e.SourceId == order && e.EntryType == RewardEntryType.SpendReversed)];

    /// <summary>An independent copy with the same ids, to compare two orders of the same operations.</summary>
    public RewardLedgerHarness Copy() => new()
    {
        Now = Now,
        CustomerId = CustomerId,
        Account = ShallowCopy(Account), // Shares its working lists, which every operation reloads first.
        Entries = [.. Entries.Select(ShallowCopy)],
        Allocations = [.. Allocations],
    };

    public IEnumerable<RewardLedgerEntry> Of(RewardEntryType type) => Entries.Where(e => e.EntryType == type);

    /// <summary>Everything persisted, for "nothing changed" assertions.</summary>
    public string Snapshot() => string.Join(
        '\n',
        Entries.Select(e => $"{e.Id} {e.EntryType} {e.Amount} {e.State} {e.AvailableAt:O} {e.ExpiresAt:O} {e.RemainingAmount} {e.SourceType} {e.SourceId} {e.OriginEntryId} {e.Reason} {e.CreatedByAdminId} {e.CreatedAt:O}")
            .Concat(Allocations.Select(a => $"{a.SpendEntryId} {a.LotEntryId} {a.Amount}"))
            .Append($"{Account.Available} {Account.Pending} {Account.UpdatedAt:O}"));

    public void ShouldHoldInvariants()
    {
        var balance = Entries.Where(e => e.State == RewardEntryState.Available).Sum(e => e.Amount);
        Account.Available.ShouldBe(balance);
        Account.Pending.ShouldBe(Entries.Where(e => e.State == RewardEntryState.Pending).Sum(e => e.Amount));
        Account.Pending.ShouldBeGreaterThanOrEqualTo(0);
        Entries.Sum(e => e.RemainingAmount ?? 0).ShouldBe(Math.Max(0, balance));

        // Only credit that was spent and not restored can create debt (docs/08 §6).
        Math.Max(0, -balance).ShouldBeLessThanOrEqualTo(CreditInOrders());

        foreach (var entry in Entries)
        {
            var isRestored = entry.EntryType == RewardEntryType.SpendReversed;
            var isAdjustment = entry.EntryType == RewardEntryType.Adjustment;
            var isLot = isRestored || (isAdjustment && entry.Amount > 0) || (entry.EntryType == RewardEntryType.Earned && entry.State == RewardEntryState.Available);
            entry.RemainingAmount.HasValue.ShouldBe(isLot);
            entry.ExpiresAt.HasValue.ShouldBe(isLot);
            entry.AvailableAt.HasValue.ShouldBe(entry.State == RewardEntryState.Available);
            if (isLot)
            {
                // Repaid debt and reversals also take from lots, without an allocation.
                var used = Allocations.Where(a => a.LotEntryId == entry.Id).Sum(a => a.Amount)
                    - Of(RewardEntryType.Expired).Where(e => e.SourceId == entry.Id).Sum(e => e.Amount);
                entry.RemainingAmount!.Value.ShouldBeInRange(0, entry.Amount - used);
            }

            (entry.Reason is not null).ShouldBe(isAdjustment);
            entry.CreatedByAdminId.HasValue.ShouldBe(isAdjustment);
            (entry.SourceType == RewardSourceType.Admin).ShouldBe(isAdjustment);

            entry.OriginEntryId.HasValue.ShouldBe(isRestored);
            if (isRestored)
            {
                Entries.Single(e => e.Id == entry.OriginEntryId).EntryType.ShouldBeOneOf(RewardEntryType.Earned, RewardEntryType.Adjustment);
                entry.ExpiresAt!.Value.ShouldBeGreaterThanOrEqualTo(entry.AvailableAt!.Value.AddHours(168));
            }
        }

        var debits = Entries.Where(e => e.EntryType == RewardEntryType.Spent || (e.EntryType == RewardEntryType.Adjustment && e.Amount < 0)).ToList();
        foreach (var debit in debits)
        {
            Allocations.Where(a => a.SpendEntryId == debit.Id).Sum(a => a.Amount).ShouldBe(-debit.Amount);
        }

        // Not ShouldAllBe, which compiles its expression on every call: too slow for the property test.
        Allocations.TrueForAll(a => a.Amount > 0 && debits.Exists(d => d.Id == a.SpendEntryId)).ShouldBeTrue("an allocation without a debit, or not positive");
        foreach (var spend in Of(RewardEntryType.Spent))
        {
            Restored(spend.SourceId).Sum(e => e.Amount).ShouldBeOneOf(0, -spend.Amount);
        }

        Entries.Where(e => e.EntryType != RewardEntryType.Expired).GroupBy(e => (e.SourceType, e.SourceId, e.EntryType, e.OriginEntryId))
            .All(g => g.Count() == 1).ShouldBeTrue("two rows with one source key");
    }

    private void Run(Guid source, Action<RewardAccount> operation)
    {
        var rows = Entries.Where(e => e.SourceId == source).ToList();
        var lotIds = rows.Where(e => e.EntryType == RewardEntryType.Earned && e.State == RewardEntryState.Available).Select(e => e.Id).ToHashSet();
        if (lotIds.Count == 0)
        {
            Run(rows, operation);
            return;
        }

        var restored = Entries.Where(e => e.OriginEntryId is { } origin && lotIds.Contains(origin)).ToList();
        lotIds.UnionWith(restored.Select(e => e.Id));
        var expired = Entries.Where(e => e.EntryType == RewardEntryType.Expired && lotIds.Contains(e.SourceId));
        Run([.. rows, .. restored, .. expired], operation, creditInOrders: CreditInOrders(), deductions: DeductionsFrom(lotIds));
    }

    private void Run(
        List<RewardLedgerEntry> sourceEntries,
        Action<RewardAccount> operation,
        List<RewardSpendAllocation>? allocations = null,
        long? creditInOrders = null,
        List<RewardSpendAllocation>? deductions = null)
    {
        Account.Load(Entries.Where(e => e.RemainingAmount > 0).ToList(), sourceEntries, allocations, creditInOrders, deductions);
        operation(Account);
        Entries.AddRange(Account.NewEntries);
        Allocations.AddRange(Account.NewAllocations);
    }

    private List<RewardSpendAllocation> DeductionsFrom(HashSet<Guid> lotIds)
    {
        var adjustments = Of(RewardEntryType.Adjustment).Select(e => e.Id).ToHashSet();
        return Allocations.FindAll(a => lotIds.Contains(a.LotEntryId) && adjustments.Contains(a.SpendEntryId));
    }

    private long CreditInOrders() => -Entries.Where(e => e.EntryType is RewardEntryType.Spent or RewardEntryType.SpendReversed).Sum(e => e.Amount);

    private static readonly Func<object, object> MemberwiseCopy =
        typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic)!.CreateDelegate<Func<object, object>>();

    private static T ShallowCopy<T>(T source)
        where T : class =>
        (T)MemberwiseCopy(source);
}
