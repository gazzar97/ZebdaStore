namespace Zebda.Domain.Rewards;

/// <summary>
/// A customer's reward credit: the balance row (<c>rewards.reward_balances</c>), the open lots and the ledger rows of the
/// sources being changed. The caller holds the balance row's lock and calls <see cref="Load"/> first.
/// <para>
/// After every operation Σ remaining of the lots = max(0, <see cref="Available"/>). A negative balance is debt, repaid by
/// later grants, additions and restores. A repeated operation changes nothing; every operation that does write expires due lots
/// first.
/// </para>
/// <para>
/// The <b>origin</b> of a lot is the <c>Earned</c> (or positive <c>Adjustment</c>) row its credit first came from: the lot
/// itself, unless it was restored from an order.
/// </para>
/// </summary>
public sealed class RewardAccount
{
    /// <summary>Restored credit is usable for at least this long (D-064): exactly 168 hours.</summary>
    public static readonly TimeSpan MinimumRestoredValidity = TimeSpan.FromDays(7);

    private readonly List<RewardLedgerEntry> _lots = [];
    private readonly List<RewardLedgerEntry> _sourceEntries = [];
    private readonly List<RewardSpendAllocation> _spendAllocations = [];
    private readonly List<RewardLedgerEntry> _newEntries = [];
    private readonly List<RewardSpendAllocation> _newAllocations = [];

    private List<RewardSpendAllocation>? _deductions;
    private long? _creditInOrders;

    private RewardAccount()
    {
    }

    public Guid CustomerId { get; private set; }

    /// <summary>Σ amount of <c>Available</c> rows, in piastres; may be negative.</summary>
    public long Available { get; private set; }

    /// <summary>Σ amount of <c>Pending</c> rows, in piastres; never negative.</summary>
    public long Pending { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Rows appended since <see cref="Load"/>, to be inserted.</summary>
    public IReadOnlyList<RewardLedgerEntry> NewEntries => _newEntries;

    /// <summary>Allocations appended since <see cref="Load"/>, to be inserted.</summary>
    public IReadOnlyList<RewardSpendAllocation> NewAllocations => _newAllocations;

    /// <summary>An empty account.</summary>
    public static RewardAccount Open(Guid customerId, DateTimeOffset now) => new() { CustomerId = customerId, UpdatedAt = now };

    /// <summary>Supplies the persisted rows the next operations need.</summary>
    /// <param name="openLots">Every lot of the customer with a remaining amount above 0, expired or not.</param>
    /// <param name="sourceEntries">
    /// Every existing row of the campaign rewards, order or adjustment being changed. For <see cref="Reverse"/> also the lots restored from
    /// those rewards and the <c>Expired</c> rows of all these lots: without them it would take expired credit back a second
    /// time. For <see cref="RestoreSpend"/> also the lots that paid the order.
    /// </param>
    /// <param name="spendAllocations">For <see cref="RestoreSpend"/>: the allocations of the order's <c>Spent</c> row.</param>
    /// <param name="creditInOrders">
    /// For <see cref="Reverse"/>: all credit the customer spent and did not get back, −Σ amount of the account's <c>Spent</c>
    /// and <c>SpendReversed</c> rows.
    /// </param>
    /// <param name="deductions">
    /// For <see cref="Reverse"/>: the allocations of negative <c>Adjustment</c> rows that took credit from the rewards' own lots
    /// or from lots restored from them.
    /// </param>
    public void Load(
        IEnumerable<RewardLedgerEntry> openLots,
        IEnumerable<RewardLedgerEntry> sourceEntries,
        IEnumerable<RewardSpendAllocation>? spendAllocations = null,
        long? creditInOrders = null,
        IEnumerable<RewardSpendAllocation>? deductions = null)
    {
        _lots.Clear();
        _lots.AddRange(openLots);
        _sourceEntries.Clear();
        _sourceEntries.AddRange(sourceEntries);
        _spendAllocations.Clear();
        _spendAllocations.AddRange(spendAllocations ?? []);
        _creditInOrders = creditInOrders;
        _deductions = deductions?.ToList();
        _newEntries.Clear();
        _newAllocations.Clear();
    }

    /// <summary>Records expected credit. It is not spendable and has no expiry until <see cref="Grant"/>.</summary>
    public void AddPending(Guid campaignRewardId, long amount, DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);
        if (Find(RewardSourceType.CampaignReward, campaignRewardId, RewardEntryType.Earned) is { } existing)
        {
            if (existing.CustomerId != CustomerId)
            {
                throw new InvalidOperationException($"Campaign reward {campaignRewardId} already belongs to another customer.");
            }

            return;
        }

        ExpireDue(now);
        Append(RewardLedgerEntry.PendingEarned(CustomerId, campaignRewardId, amount, now));
        Pending = checked(Pending + amount);
        UpdatedAt = now;
    }

    /// <summary>Makes pending credit available. Debt is repaid first; only the rest is spendable.</summary>
    public void Grant(Guid campaignRewardId, int expiresInDays, DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(expiresInDays);
        var earned = GetEarned(campaignRewardId);
        if (earned.State == RewardEntryState.Available || IsReversed(campaignRewardId))
        {
            return;
        }

        ExpireDue(now);
        var debt = checked(-Math.Min(0, Available));
        earned.Grant(now, now + TimeSpan.FromDays(expiresInDays), earned.Amount - Math.Min(earned.Amount, debt));
        _lots.Add(earned);
        Pending = checked(Pending - earned.Amount);
        Available = checked(Available + earned.Amount);
        UpdatedAt = now;
    }

    /// <summary>Cancels credit that is still pending; does nothing once it was granted.</summary>
    public void VoidPending(Guid campaignRewardId, DateTimeOffset now)
    {
        var earned = GetEarned(campaignRewardId);
        if (earned.State == RewardEntryState.Available || IsReversed(campaignRewardId))
        {
            return;
        }

        ExpireDue(now);
        Append(RewardLedgerEntry.Debit(
            CustomerId, RewardEntryType.Reversed, earned.Amount, RewardEntryState.Pending, RewardSourceType.CampaignReward, campaignRewardId, now));
        Pending = checked(Pending - earned.Amount);
        UpdatedAt = now;
    }

    /// <summary>
    /// Takes back the part of granted credit that neither expired nor was deducted by an admin, counting the reward's own lot and
    /// the lots restored from it, and never more than the credit the customer still holds or has in orders: so only spent credit can create debt
    /// (docs/08 §6). It is taken from the own lot, then the restored ones, then the other lots, each in spend order; what is
    /// left becomes debt. The first reversal always writes its <c>Reversed</c> row, with amount 0 when nothing can be taken, so
    /// that a later repeat cannot take newer credit. Credit that is still pending is voided instead.
    /// </summary>
    public void Reverse(Guid campaignRewardId, DateTimeOffset now)
    {
        var earned = GetEarned(campaignRewardId);
        if (earned.State == RewardEntryState.Pending)
        {
            VoidPending(campaignRewardId, now);
            return;
        }

        if (IsReversed(campaignRewardId))
        {
            return;
        }

        var creditInOrders = _creditInOrders ?? throw new InvalidOperationException("A reversal needs the customer's credit in orders.");
        ExpireDue(now);
        var notTakenYet = checked(earned.Amount - ExpiredOrDeductedAmountOf(earned));
        var amount = Math.Min(notTakenYet, checked(Available + creditInOrders));
        Append(RewardLedgerEntry.Debit(
            CustomerId, RewardEntryType.Reversed, amount, RewardEntryState.Available, RewardSourceType.CampaignReward, campaignRewardId, now));
        Available = checked(Available - amount);
        UpdatedAt = now;

        var left = amount;
        foreach (var lot in InSpendOrder().OrderBy(l => l.Id == earned.Id ? 0 : l.OriginEntryId == earned.Id ? 1 : 2))
        {
            left -= lot.Take(left);
        }
    }

    /// <summary>
    /// Pays <paramref name="amount"/> of an order from the lots. Returns <c>false</c> and changes nothing when the
    /// spendable credit is smaller.
    /// </summary>
    public bool TrySpend(Guid orderId, long amount, DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);
        if (Find(RewardSourceType.Order, orderId, RewardEntryType.Spent) is { } existing)
        {
            return existing.CustomerId == CustomerId && existing.Amount == -amount
                ? true
                : throw new InvalidOperationException($"Order {orderId} already spent a different credit amount.");
        }

        if (SpendableAt(now) < amount)
        {
            return false;
        }

        ExpireDue(now);
        var spend = RewardLedgerEntry.Debit(
            CustomerId, RewardEntryType.Spent, amount, RewardEntryState.Available, RewardSourceType.Order, orderId, now);
        Append(spend);
        Available = checked(Available - amount);
        UpdatedAt = now;
        TakeFromLots(spend, amount);
        return true;
    }

    /// <summary>
    /// A manual change by an admin. An addition is a new lot that expires after <paramref name="expiresInDays"/> days (D-065)
    /// and repays debt first; the days are not used for a deduction. A deduction takes at most the spendable credit, so it
    /// never creates debt, from the lots in spend order and with an allocation for each. An <paramref name="adjustmentId"/>
    /// that was used before changes nothing.
    /// </summary>
    public RewardAdjustment Adjust(Guid adjustmentId, long amount, string reason, Guid adminId, int expiresInDays, DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfZero(amount);
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        if (Find(RewardSourceType.Admin, adjustmentId, RewardEntryType.Adjustment) is { } existing)
        {
            var isSame = existing.CustomerId == CustomerId && existing.CreatedByAdminId == adminId && existing.Amount == amount && existing.Reason == reason;
            return isSame ? new(RewardAdjustmentOutcome.AlreadyApplied, existing) : new(RewardAdjustmentOutcome.KeyConflict, null);
        }

        if (amount < 0)
        {
            if (SpendableAt(now) < checked(-amount))
            {
                return new(RewardAdjustmentOutcome.InsufficientCredit, null);
            }

            ExpireDue(now);
            var deduction = RewardLedgerEntry.Deduction(CustomerId, adjustmentId, checked(-amount), reason, adminId, now);
            Append(deduction);
            TakeFromLots(deduction, checked(-amount));
            Available = checked(Available + amount);
            UpdatedAt = now;
            return new(RewardAdjustmentOutcome.Applied, deduction);
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(expiresInDays);
        ExpireDue(now);
        var debt = checked(-Math.Min(0, Available));
        var lot = RewardLedgerEntry.AdjustmentLot(
            CustomerId, adjustmentId, amount, amount - Math.Min(amount, debt), reason, adminId, now + TimeSpan.FromDays(expiresInDays), now);
        Append(lot);
        _lots.Add(lot);
        Available = checked(Available + amount);
        UpdatedAt = now;
        return new(RewardAdjustmentOutcome.Applied, lot);
    }

    /// <summary>
    /// Gives back the credit an order spent (D-064) as new lots, one per origin. Each keeps the latest expiry of the lots that
    /// paid, but at least <see cref="MinimumRestoredValidity"/>. Debt is repaid first, from the lots that expire earliest. The
    /// old lots and allocations stay as they are. Does nothing when the order spent no credit or was already restored.
    /// </summary>
    public void RestoreSpend(Guid orderId, DateTimeOffset now)
    {
        if (Find(RewardSourceType.Order, orderId, RewardEntryType.Spent) is not { } spend)
        {
            return;
        }

        if (spend.CustomerId != CustomerId)
        {
            throw new InvalidOperationException($"The credit of order {orderId} was spent by another customer.");
        }

        if (Find(RewardSourceType.Order, orderId, RewardEntryType.SpendReversed) is not null)
        {
            return;
        }

        var restored = RestoredByOrigin(spend, now);
        ExpireDue(now);
        var debt = checked(-Math.Min(0, Available));
        foreach (var (originId, amount, expiresAt) in restored)
        {
            var repaid = Math.Min(amount, debt);
            debt -= repaid;
            var lot = RewardLedgerEntry.RestoredLot(CustomerId, orderId, originId, amount, amount - repaid, expiresAt, now);
            Append(lot);
            _lots.Add(lot);
            Available = checked(Available + amount);
        }

        UpdatedAt = now;
    }

    /// <summary>What each origin paid of the order and its new expiry; earliest expiry first (none last), then lowest origin id.</summary>
    private List<(Guid OriginId, long Amount, DateTimeOffset? ExpiresAt)> RestoredByOrigin(RewardLedgerEntry spend, DateTimeOffset now)
    {
        var paid = _spendAllocations
            .Where(a => a.SpendEntryId == spend.Id)
            .Select(a => (a.Amount, Lot: _sourceEntries.Find(e => e.Id == a.LotEntryId)
                ?? throw new InvalidOperationException($"Lot {a.LotEntryId}, which paid spend {spend.Id}, is not loaded.")))
            .ToList();
        if (paid.Aggregate(0L, (sum, p) => checked(sum + p.Amount)) != -spend.Amount)
        {
            throw new InvalidOperationException($"The allocations of spend {spend.Id} do not add up to its amount.");
        }

        var earliest = now + MinimumRestoredValidity;
        return
        [
            .. paid
                .GroupBy(p => p.Lot.OriginEntryId ?? p.Lot.Id)
                .Select(g => (
                    OriginId: g.Key,
                    Amount: g.Sum(p => p.Amount),
                    ExpiresAt: g.Any(p => p.Lot.ExpiresAt is null) ? null : g.Max(p => p.Lot.ExpiresAt > earliest ? p.Lot.ExpiresAt : earliest)))
                .OrderBy(r => r.ExpiresAt is null).ThenBy(r => r.ExpiresAt).ThenBy(r => r.OriginId),
        ];
    }

    /// <summary>Writes the <c>Expired</c> row of every lot that is due; the credit was already unusable.</summary>
    public void ExpireDue(DateTimeOffset now)
    {
        foreach (var lot in InSpendOrder().Where(l => l.IsExpired(now) && l.RemainingAmount > 0))
        {
            var expired = lot.Take(lot.Amount);
            Append(RewardLedgerEntry.Debit(
                CustomerId, RewardEntryType.Expired, expired, RewardEntryState.Available, RewardSourceType.LedgerEntry, lot.Id, now));
            Available = checked(Available - expired);
            UpdatedAt = now;
        }
    }

    private long SpendableAt(DateTimeOffset now) =>
        _lots.Where(l => !l.IsExpired(now)).Aggregate(0L, (sum, l) => checked(sum + (l.RemainingAmount ?? 0)));

    /// <summary>Consumes the lots in spend order and records what each of them paid of <paramref name="debit"/>.</summary>
    private void TakeFromLots(RewardLedgerEntry debit, long amount)
    {
        var left = amount;
        foreach (var lot in InSpendOrder())
        {
            var taken = lot.Take(left);
            if (taken > 0)
            {
                _newAllocations.Add(RewardSpendAllocation.Create(debit.Id, lot.Id, taken));
                left -= taken;
            }
        }
    }

    /// <summary>Earliest expiry first (no expiry last), then earliest available, then id.</summary>
    private List<RewardLedgerEntry> InSpendOrder() =>
        [.. _lots.OrderBy(l => l.ExpiresAt is null).ThenBy(l => l.ExpiresAt).ThenBy(l => l.AvailableAt).ThenBy(l => l.Id)];

    private RewardLedgerEntry GetEarned(Guid campaignRewardId) =>
        Find(RewardSourceType.CampaignReward, campaignRewardId, RewardEntryType.Earned)
        ?? throw new InvalidOperationException($"Campaign reward {campaignRewardId} has no ledger entry for this customer.");

    /// <summary>What expired or was deducted of the credit that came from this row: from its own lot and from every lot restored from it.</summary>
    private long ExpiredOrDeductedAmountOf(RewardLedgerEntry origin)
    {
        var deductions = _deductions ?? throw new InvalidOperationException("A reversal needs the deductions from the reward's lots.");
        var lotIds = _sourceEntries.Where(e => e.OriginEntryId == origin.Id).Select(e => e.Id).Append(origin.Id).ToHashSet();
        var expired = _sourceEntries
            .Where(e => e.EntryType == RewardEntryType.Expired && e.SourceType == RewardSourceType.LedgerEntry && lotIds.Contains(e.SourceId))
            .Sum(e => checked(-e.Amount));
        return checked(expired + deductions.Where(d => lotIds.Contains(d.LotEntryId)).Sum(d => d.Amount));
    }

    private bool IsReversed(Guid campaignRewardId) =>
        Find(RewardSourceType.CampaignReward, campaignRewardId, RewardEntryType.Reversed) is not null;

    private RewardLedgerEntry? Find(RewardSourceType sourceType, Guid sourceId, RewardEntryType entryType) =>
        _sourceEntries.Find(e => e.SourceType == sourceType && e.SourceId == sourceId && e.EntryType == entryType);

    private void Append(RewardLedgerEntry entry)
    {
        _newEntries.Add(entry);
        _sourceEntries.Add(entry);
    }
}

/// <summary>Result of <see cref="RewardAccount.Adjust"/>; the row when it was written now or earlier.</summary>
public sealed record RewardAdjustment(RewardAdjustmentOutcome Outcome, RewardLedgerEntry? Entry);

public enum RewardAdjustmentOutcome
{
    Applied,

    /// <summary>The same adjustment was stored before.</summary>
    AlreadyApplied,

    /// <summary>The deduction is larger than the spendable credit.</summary>
    InsufficientCredit,

    /// <summary>The id was used for another customer, admin, amount or reason.</summary>
    KeyConflict,
}
