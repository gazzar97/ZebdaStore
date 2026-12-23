using Zebda.Domain.Common;

namespace Zebda.Domain.Catalog;

/// <summary>Why the stock of a variant changed (<c>stock_movements.reason</c>).</summary>
public enum StockMovementReason
{
    /// <summary>Admin: goods received (delta &gt; 0).</summary>
    Restock,

    /// <summary>Admin: damaged/expired goods written off (delta &lt; 0).</summary>
    Damaged,

    /// <summary>Admin: stock-take correction (any non-zero delta).</summary>
    Correction,

    /// <summary>Admin: anything else (any non-zero delta, note required).</summary>
    Other,

    /// <summary>Order placed (P4).</summary>
    OrderPlaced,

    /// <summary>Order cancelled (P4).</summary>
    OrderCancelled,

    /// <summary>Order returned (P4).</summary>
    OrderReturned,
}

/// <summary>
/// One stock change (<c>catalog.stock_movements</c>): append-only, itself the stock audit trail (not
/// <see cref="IAuditable"/>). <c>stock_qty</c> always equals the sum of a variant's movement deltas.
/// </summary>
public sealed class StockMovement : Entity
{
    private StockMovement()
    {
    }

    public Guid VariantId { get; private set; }

    public int Delta { get; private set; }

    public StockMovementReason Reason { get; private set; }

    public string? Note { get; private set; }

    public Guid? ReferenceId { get; private set; }

    public Guid? AdminUserId { get; private set; }

    public int StockAfter { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>The request's <c>Idempotency-Key</c>; only admin adjustments through the API have one (docs/05 §3.2).</summary>
    public Guid? IdempotencyKey { get; private set; }

    /// <summary>A movement for an applied change; <paramref name="stockAfter"/> is the quantity returned by the conditional update.</summary>
    public static StockMovement Create(
        Guid variantId,
        int delta,
        StockMovementReason reason,
        string? note,
        Guid? referenceId,
        Guid? adminUserId,
        int stockAfter,
        DateTimeOffset now,
        Guid? idempotencyKey = null)
    {
        ArgumentOutOfRangeException.ThrowIfZero(delta);
        ArgumentOutOfRangeException.ThrowIfNegative(stockAfter);

        return new StockMovement
        {
            VariantId = variantId,
            Delta = delta,
            Reason = reason,
            Note = TrimNote(note),
            ReferenceId = referenceId,
            AdminUserId = adminUserId,
            StockAfter = stockAfter,

            // PostgreSQL keeps microseconds: a repeat, which reads the row, must give the same time as the first answer.
            CreatedAt = now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMicrosecond)),
            IdempotencyKey = idempotencyKey,
        };
    }

    /// <summary>An admin adjustment (no reference id); <paramref name="adminUserId"/> is null for system seeding.</summary>
    public static StockMovement ForAdjustment(
        Guid variantId,
        int delta,
        StockMovementReason reason,
        string? note,
        Guid? adminUserId,
        int stockAfter,
        DateTimeOffset now,
        Guid? idempotencyKey = null) =>
        Create(variantId, delta, reason, note, referenceId: null, adminUserId, stockAfter, now, idempotencyKey);

    /// <summary>Whether a request with this movement's key is a repeat of it, not another request.</summary>
    public bool IsSameAdjustment(Guid variantId, int delta, StockMovementReason reason, string? note, Guid? adminUserId) =>
        VariantId == variantId && Delta == delta && Reason == reason && Note == TrimNote(note) && AdminUserId == adminUserId;

    private static string? TrimNote(string? note) => string.IsNullOrWhiteSpace(note) ? null : note.Trim();
}

/// <summary>Admin adjustment rules (docs/05 §3.2): sign per reason, |delta| 1–100 000, note ≤ 200 and required for <c>Other</c>.</summary>
public static class StockAdjustmentRules
{
    public const int MaxAbsDelta = 100_000;
    public const int MaxNoteLength = 200;

    /// <summary>An admin adjustment may not raise <c>stock_qty</c> above this (P4 overflow review, D-054); order movements never check it.</summary>
    public const int MaxStock = 100_000_000;

    /// <summary>The <c>errors.delta</c> message when an adjustment would pass <see cref="MaxStock"/> (06 §3.2).</summary>
    public const string MaxStockMessage = "المخزون بعد التعديل لا يمكن أن يتجاوز 100,000,000";

    /// <summary>The field error of an adjustment that would pass <see cref="MaxStock"/>.</summary>
    public static Error StockCeilingExceeded => CatalogErrors.Field("delta", MaxStockMessage);

    public static IReadOnlyList<StockMovementReason> AdminReasons { get; } =
        [StockMovementReason.Restock, StockMovementReason.Damaged, StockMovementReason.Correction, StockMovementReason.Other];

    /// <summary>The first rule broken as a field error (<c>delta</c>, <c>reason</c> or <c>note</c>), or <c>null</c>.</summary>
    public static Error? Validate(int delta, StockMovementReason reason, string? note)
    {
        if (!AdminReasons.Contains(reason))
        {
            return CatalogErrors.Field("reason", "سبب التعديل غير صحيح");
        }

        if (delta == 0 || Math.Abs((long)delta) > MaxAbsDelta)
        {
            return CatalogErrors.Field("delta", $"الكمية يجب أن تكون بين 1 و{MaxAbsDelta} (موجبة أو سالبة)");
        }

        if (reason == StockMovementReason.Restock && delta < 0)
        {
            return CatalogErrors.Field("delta", "التوريد يجب أن يكون بكمية موجبة");
        }

        if (reason == StockMovementReason.Damaged && delta > 0)
        {
            return CatalogErrors.Field("delta", "التالف يجب أن يكون بكمية سالبة");
        }

        if (note is { Length: > MaxNoteLength })
        {
            return CatalogErrors.Field("note", $"الملاحظة يجب ألا تزيد عن {MaxNoteLength} حرف");
        }

        if (reason == StockMovementReason.Other && string.IsNullOrWhiteSpace(note))
        {
            return CatalogErrors.Field("note", "الملاحظة مطلوبة عند اختيار «أخرى»");
        }

        return null;
    }
}
