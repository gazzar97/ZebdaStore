using Zebda.Domain.Catalog;
using static Zebda.Domain.Tests.Catalog.CatalogTestData;

namespace Zebda.Domain.Tests.Catalog;

public class StockAdjustmentRulesTests
{
    [Theory]
    [InlineData(24, StockMovementReason.Restock, null)]
    [InlineData(-3, StockMovementReason.Damaged, null)]
    [InlineData(-3, StockMovementReason.Correction, null)]
    [InlineData(3, StockMovementReason.Correction, null)]
    [InlineData(1, StockMovementReason.Other, "هدية")]
    [InlineData(100_000, StockMovementReason.Restock, null)]
    [InlineData(-100_000, StockMovementReason.Damaged, null)]
    public void Valid(int delta, StockMovementReason reason, string? note) =>
        StockAdjustmentRules.Validate(delta, reason, note).ShouldBeNull();

    [Theory]
    [InlineData(0, StockMovementReason.Correction, null, "delta")]
    [InlineData(100_001, StockMovementReason.Restock, null, "delta")]
    [InlineData(int.MinValue, StockMovementReason.Damaged, null, "delta")]
    [InlineData(-1, StockMovementReason.Restock, null, "delta")]
    [InlineData(1, StockMovementReason.Damaged, null, "delta")]
    [InlineData(1, StockMovementReason.Other, null, "note")]
    [InlineData(1, StockMovementReason.Other, "   ", "note")]
    [InlineData(1, StockMovementReason.OrderPlaced, null, "reason")]
    [InlineData(1, StockMovementReason.OrderReturned, null, "reason")]
    [InlineData(1, (StockMovementReason)99, null, "reason")]
    public void Invalid_ReportsTheField(int delta, StockMovementReason reason, string? note, string field) =>
        StockAdjustmentRules.Validate(delta, reason, note)!.FieldErrors!.Keys.ShouldBe([field]);

    [Fact]
    public void NoteOver200Characters_IsRejected()
    {
        StockAdjustmentRules.Validate(1, StockMovementReason.Correction, new string('x', 200)).ShouldBeNull();
        StockAdjustmentRules.Validate(1, StockMovementReason.Correction, new string('x', 201))!.FieldErrors!.Keys.ShouldBe(["note"]);
    }

    [Fact]
    public void ForAdjustment_TrimsTheNote_AndHasNoReference()
    {
        var admin = Guid.NewGuid();
        var variant = Guid.NewGuid();

        var movement = StockMovement.ForAdjustment(variant, 24, StockMovementReason.Restock, "  شحنة  ", admin, 31, Now);

        movement.VariantId.ShouldBe(variant);
        movement.Delta.ShouldBe(24);
        movement.Reason.ShouldBe(StockMovementReason.Restock);
        movement.Note.ShouldBe("شحنة");
        movement.ReferenceId.ShouldBeNull();
        movement.AdminUserId.ShouldBe(admin);
        movement.StockAfter.ShouldBe(31);
        movement.CreatedAt.ShouldBe(Now);
        StockMovement.ForAdjustment(variant, -1, StockMovementReason.Damaged, " ", null, 0, Now).Note.ShouldBeNull();
    }

    [Fact]
    public void Create_KeepsTheKey_AndCutsTheTimeToMicroseconds()
    {
        var key = Guid.CreateVersion7();

        var movement = StockMovement.ForAdjustment(Guid.NewGuid(), 1, StockMovementReason.Restock, null, null, 1, Now.AddTicks(1_234_567), key);

        movement.IdempotencyKey.ShouldBe(key);
        movement.CreatedAt.ShouldBe(Now.AddTicks(1_234_560));
        StockMovement.ForAdjustment(Guid.NewGuid(), 1, StockMovementReason.Restock, null, null, 1, Now).IdempotencyKey.ShouldBeNull();
    }

    [Fact]
    public void IsSameAdjustment_ComparesEverythingTheRequestCanChange()
    {
        var (variant, admin) = (Guid.NewGuid(), Guid.NewGuid());
        var movement = StockMovement.ForAdjustment(variant, 5, StockMovementReason.Correction, "جرد", admin, 5, Now);
        var without = StockMovement.ForAdjustment(variant, 5, StockMovementReason.Correction, null, admin, 5, Now);

        movement.IsSameAdjustment(variant, 5, StockMovementReason.Correction, " جرد ", admin).ShouldBeTrue();
        without.IsSameAdjustment(variant, 5, StockMovementReason.Correction, "  ", admin).ShouldBeTrue();
        movement.IsSameAdjustment(Guid.NewGuid(), 5, StockMovementReason.Correction, "جرد", admin).ShouldBeFalse();
        movement.IsSameAdjustment(variant, 6, StockMovementReason.Correction, "جرد", admin).ShouldBeFalse();
        movement.IsSameAdjustment(variant, 5, StockMovementReason.Restock, "جرد", admin).ShouldBeFalse();
        movement.IsSameAdjustment(variant, 5, StockMovementReason.Correction, null, admin).ShouldBeFalse();
        movement.IsSameAdjustment(variant, 5, StockMovementReason.Correction, "جرد", Guid.NewGuid()).ShouldBeFalse();
        movement.IsSameAdjustment(variant, 5, StockMovementReason.Correction, "جرد", null).ShouldBeFalse();
    }

    [Fact]
    public void Create_RejectsZeroDeltaAndNegativeStock()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => StockMovement.Create(Guid.NewGuid(), 0, StockMovementReason.Restock, null, null, null, 1, Now));
        Should.Throw<ArgumentOutOfRangeException>(() => StockMovement.Create(Guid.NewGuid(), -1, StockMovementReason.Damaged, null, null, null, -1, Now));
    }
}
