using Zebda.Domain.Common;
using Zebda.Domain.Ordering;
using static Zebda.Domain.Tests.Ordering.OrderTestData;

namespace Zebda.Domain.Tests.Ordering;

public class OrderTests
{
    private static readonly DateTimeOffset Later = PlacedAt.AddHours(1);

    [Fact]
    public void Place_CopiesTheSnapshotsAndWritesThePlacementRow()
    {
        var placement = Placement();

        var order = Order.Place(placement);

        order.Id.ShouldBe(placement.Id);
        order.OrderNumber.ShouldBe("ZB-260001");
        order.CustomerId.ShouldBe(CustomerId);
        order.GroupOrderId.ShouldBeNull();
        order.Status.ShouldBe(OrderStatus.Pending);
        order.CustomerName.ShouldBe("أحمد علي");
        order.CustomerPhone.ShouldBe("+201001234567");
        order.DeliveryAddress.ShouldBe(Address());
        (order.Subtotal, order.DiscountTotal, order.CreditApplied, order.DeliveryFee, order.Total).ShouldBe((6400L, 1216L, 0L, 2500L, 7684L));
        order.PromoCode.ShouldBe("ZEBDA10");
        order.Notes.ShouldBe("الدور التالت");
        order.IdempotencyKey.ShouldBe(placement.IdempotencyKey);
        order.PlacedAt.ShouldBe(PlacedAt);
        order.UpdatedAt.ShouldBe(PlacedAt);
        (order.ConfirmedAt, order.DeliveredAt, order.CancelledAt, order.ReturnedAt, order.CancellationReason).ShouldBe((null, null, null, null, null));

        var item = order.Items.ShouldHaveSingleItem();
        (item.OrderId, item.Position, item.VariantId, item.Sku, item.Quantity, item.LineSubtotal, item.LineDiscount, item.AddedByCustomerId)
            .ShouldBe((order.Id, 0, VariantB, "MLK-1L", 2, 6400L, 1216L, CustomerId));
        item.UnitPrice.ShouldBe(3500);
        item.UnitSalePrice.ShouldBe(3200);
        item.ImageId.ShouldNotBeNull();
        item.ProductName.ShouldBe("لبن كامل الدسم");
        item.VariantName.ShouldBe("١ لتر");

        order.Discounts.Select(d => (d.Position, d.Source, d.Label, d.Amount)).ShouldBe(
        [
            (0, OrderDiscountSource.Promotion, "خصم ١٠٪ على الألبان", 640L),
            (1, OrderDiscountSource.PromoCode, "كود الخصم ZEBDA10", 576L),
        ]);
        order.Discounts.ShouldAllBe(d => d.OrderId == order.Id && d.SourceId != null);

        var history = order.History.ShouldHaveSingleItem();
        (history.FromStatus, history.ToStatus, history.ActorType, history.ActorId, history.Reason, history.CreatedAt)
            .ShouldBe(((OrderStatus?)null, OrderStatus.Pending, OrderActorType.Customer, (Guid?)CustomerId, (string?)null, PlacedAt));
        order.Transitions.ShouldBeEmpty();
    }

    [Fact]
    public void Place_EmptyNotesAndPromoCodeBecomeNull()
    {
        var order = Order.Place(Placement(b =>
        {
            b.Notes = "   ";
            b.PromoCode = " ";
            b.Discounts.RemoveAt(1);
            b.Lines[0] = b.Lines[0] with { LineDiscount = 640 };
            b.DiscountTotal = 640;
            b.Total = 8260;
        }));

        order.Notes.ShouldBeNull();
        order.PromoCode.ShouldBeNull();
        order.Total.ShouldBe(8260);
    }

    [Fact]
    public void Place_RewardCreditIsNotAllocatedToLines()
    {
        var order = Order.Place(Placement(b =>
        {
            b.CreditApplied = 500;
            b.Discounts.Add(new OrderDiscountData(OrderDiscountSource.RewardCredit, null, "رصيد المكافآت", 500));
            b.Total = 7184;
        }));

        order.Discounts.Last().Source.ShouldBe(OrderDiscountSource.RewardCredit);
        order.Total.ShouldBe(7184);
    }

    public static TheoryData<string> BrokenPlacements() =>
    [
        "no lines", "subtotal", "line subtotal", "line discount sum", "discount sum", "total", "line discount above subtotal",
        "negative line discount", "quantity", "unit price", "sale price", "discount amount", "negative fee", "notes", "positions",
        "credit mismatch", "number", "name", "phone", "key", "sku",
    ];

    [Theory]
    [MemberData(nameof(BrokenPlacements))]
    public void Place_RejectsInconsistentData(string broken)
    {
        var placement = Placement(b =>
        {
            switch (broken)
            {
                case "no lines": b.Lines.Clear(); break;
                case "subtotal": b.Subtotal = 6401; b.Total = 7685; break;
                case "line subtotal": b.Lines[0] = b.Lines[0] with { LineSubtotal = 7000 }; b.Subtotal = 7000; b.Total = 8284; break;
                case "line discount sum": b.Lines[0] = b.Lines[0] with { LineDiscount = 1000 }; break;
                case "discount sum": b.Discounts[0] = b.Discounts[0] with { Amount = 600 }; break;
                case "total": b.Total = 7683; break;
                case "line discount above subtotal": b.Lines[0] = b.Lines[0] with { LineDiscount = 6401 }; break;
                case "negative line discount": b.Lines[0] = b.Lines[0] with { LineDiscount = -1 }; break;
                case "quantity": b.Lines[0] = b.Lines[0] with { Quantity = 1000, LineSubtotal = 3_200_000 }; b.Subtotal = 3_200_000; break;
                case "unit price": b.Lines[0] = b.Lines[0] with { UnitPrice = 0 }; break;
                case "sale price": b.Lines[0] = b.Lines[0] with { UnitSalePrice = 0 }; break;
                case "discount amount": b.Discounts.Add(new OrderDiscountData(OrderDiscountSource.Promotion, null, "x", 0)); break;
                case "negative fee": b.DeliveryFee = -1; b.Total = 5183; break;
                case "notes": b.Notes = new string('a', 301); break;
                case "positions": b.Lines.Add(b.Lines[0] with { VariantId = VariantA }); break;
                case "credit mismatch": b.CreditApplied = 100; b.Total = 7584; break;
                case "number": break;
                case "name": break;
                case "phone": break;
                case "key": b.IdempotencyKey = " "; break;
                case "sku": b.Lines[0] = b.Lines[0] with { Sku = "" }; break;
            }
        });
        placement = broken switch
        {
            "number" => placement with { OrderNumber = "260001" },
            "name" => placement with { CustomerName = " " },
            "phone" => placement with { CustomerPhone = "" },
            _ => placement,
        };

        Should.Throw<ArgumentException>(() => Order.Place(placement));
    }

    [Fact]
    public void Place_RejectsNull() => Should.Throw<ArgumentNullException>(() => Order.Place(null!));

    [Theory]
    [InlineData(OrderStatus.Confirmed)]
    [InlineData(OrderStatus.Preparing)]
    [InlineData(OrderStatus.OutForDelivery)]
    [InlineData(OrderStatus.Delivered)]
    public void AdminForward_WalksTheChainWithTimestampsHistoryAndEvents(OrderStatus target)
    {
        var order = Order.Place(Placement());
        var at = Later;
        foreach (var step in new[] { OrderStatus.Confirmed, OrderStatus.Preparing, OrderStatus.OutForDelivery, OrderStatus.Delivered })
        {
            at = at.AddMinutes(5);
            var from = order.Status;
            order.ChangeStatusByAdmin(step, AdminId, step == OrderStatus.Preparing ? "  بدأنا  " : null, at).Value.ShouldBeTrue();
            order.Status.ShouldBe(step);
            order.UpdatedAt.ShouldBe(at);
            var row = order.History[^1];
            (row.FromStatus, row.ToStatus, row.ActorType, row.ActorId, row.CreatedAt).ShouldBe(((OrderStatus?)from, step, OrderActorType.Admin, (Guid?)AdminId, at));
            row.Reason.ShouldBe(step == OrderStatus.Preparing ? "بدأنا" : null);
            order.Transitions[^1].ShouldBe(new OrderTransition(from, step, OrderActorType.Admin, at));
            if (step == target)
            {
                break;
            }
        }

        order.ConfirmedAt.ShouldNotBeNull();
        order.DeliveredAt.HasValue.ShouldBe(target == OrderStatus.Delivered);
        order.History.Count.ShouldBe(1 + order.Transitions.Count);
    }

    [Fact]
    public void AdminForward_RepeatIsANoOp()
    {
        var order = Order.Place(Placement());
        order.ChangeStatusByAdmin(OrderStatus.Confirmed, AdminId, null, Later).Value.ShouldBeTrue();

        order.ChangeStatusByAdmin(OrderStatus.Confirmed, AdminId, null, Later.AddMinutes(1)).Value.ShouldBeFalse();

        order.History.Count.ShouldBe(2);
        order.Transitions.Count.ShouldBe(1);
        order.UpdatedAt.ShouldBe(Later);
        order.ConfirmedAt.ShouldBe(Later);
    }

    [Theory]
    [InlineData(OrderStatus.Preparing)]
    [InlineData(OrderStatus.Delivered)]
    [InlineData(OrderStatus.Cancelled)]
    [InlineData(OrderStatus.Returned)]
    [InlineData(OrderStatus.Pending)]
    public void AdminForward_SkipsBackwardsAndNonForwardTargetsAreInvalid(OrderStatus to)
    {
        var order = Order.Place(Placement());
        if (to == OrderStatus.Pending)
        {
            order.ChangeStatusByAdmin(OrderStatus.Confirmed, AdminId, null, Later);
        }

        order.ChangeStatusByAdmin(to, AdminId, null, Later.AddMinutes(1)).Error.ShouldBe(OrderErrors.InvalidTransition);
        order.Transitions.Count.ShouldBe(to == OrderStatus.Pending ? 1 : 0);
    }

    [Theory]
    [InlineData(OrderStatus.Pending)]
    [InlineData(OrderStatus.Confirmed)]
    public void CustomerCancel_AllowedInPendingAndConfirmed(OrderStatus from)
    {
        var order = OrderIn(from);

        order.CancelByCustomer(CustomerId, " غيرت رأيي ", Later).Value.ShouldBeTrue();

        order.Status.ShouldBe(OrderStatus.Cancelled);
        order.CancelledAt.ShouldBe(Later);
        order.CancellationReason.ShouldBe("غيرت رأيي");
        order.CancelledByCustomer.ShouldBeTrue();
        var row = order.History[^1];
        (row.FromStatus, row.ToStatus, row.ActorType, row.ActorId, row.Reason).ShouldBe(((OrderStatus?)from, OrderStatus.Cancelled, OrderActorType.Customer, (Guid?)CustomerId, "غيرت رأيي"));
        order.Transitions[^1].ShouldBe(new OrderTransition(from, OrderStatus.Cancelled, OrderActorType.Customer, Later));
    }

    [Fact]
    public void CustomerCancel_AgainIsANoOp_AlsoAfterAnAdminCancel()
    {
        var order = Order.Place(Placement());
        order.CancelByAdmin(AdminId, "مكرر", Later).Value.ShouldBeTrue();

        order.CancelByCustomer(CustomerId, "غيرت رأيي", Later.AddMinutes(1)).Value.ShouldBeFalse();

        order.CancellationReason.ShouldBe("مكرر");
        order.CancelledByCustomer.ShouldBeFalse();
        order.History.Count.ShouldBe(2);
    }

    [Theory]
    [InlineData(OrderStatus.Preparing)]
    [InlineData(OrderStatus.OutForDelivery)]
    [InlineData(OrderStatus.Delivered)]
    [InlineData(OrderStatus.Returned)]
    public void CustomerCancel_LaterStatusesCannotCancel(OrderStatus from)
    {
        var order = OrderIn(from);

        order.CancelByCustomer(CustomerId, "غيرت رأيي", Later.AddDays(1)).Error.ShouldBe(OrderErrors.CannotCancel);
        order.Status.ShouldBe(from);
    }

    [Theory]
    [InlineData(OrderStatus.Pending)]
    [InlineData(OrderStatus.Confirmed)]
    [InlineData(OrderStatus.Preparing)]
    [InlineData(OrderStatus.OutForDelivery)]
    public void AdminCancel_AllowedUntilOutForDelivery(OrderStatus from)
    {
        var order = OrderIn(from);

        order.CancelByAdmin(AdminId, "رفض الاستلام", Later.AddDays(1)).Value.ShouldBeTrue();

        order.Status.ShouldBe(OrderStatus.Cancelled);
        order.CancellationReason.ShouldBe("رفض الاستلام");
        order.CancelledAt.ShouldBe(Later.AddDays(1));
        order.History[^1].ActorType.ShouldBe(OrderActorType.Admin);
        order.Transitions[^1].To.ShouldBe(OrderStatus.Cancelled);
        order.CancelByAdmin(AdminId, "مرة أخرى", Later.AddDays(2)).Value.ShouldBeFalse();
    }

    [Theory]
    [InlineData(OrderStatus.Delivered)]
    [InlineData(OrderStatus.Returned)]
    public void AdminCancel_DeliveredOrReturnedIsInvalid(OrderStatus from) =>
        OrderIn(from).CancelByAdmin(AdminId, "x", Later.AddDays(1)).Error.ShouldBe(OrderErrors.InvalidTransition);

    [Fact]
    public void Return_OnlyFromDelivered()
    {
        var order = OrderIn(OrderStatus.Delivered);

        order.Return(AdminId, "المنتج تالف", Later.AddDays(1)).Value.ShouldBeTrue();

        order.Status.ShouldBe(OrderStatus.Returned);
        order.ReturnedAt.ShouldBe(Later.AddDays(1));
        order.CancellationReason.ShouldBeNull();
        order.History[^1].Reason.ShouldBe("المنتج تالف");
        order.Return(AdminId, "مرة أخرى", Later.AddDays(2)).Value.ShouldBeFalse();
        OrderIn(OrderStatus.OutForDelivery).Return(AdminId, "x", Later.AddDays(1)).Error.ShouldBe(OrderErrors.InvalidTransition);
        OrderIn(OrderStatus.Cancelled).Return(AdminId, "x", Later.AddDays(1)).Error.ShouldBe(OrderErrors.InvalidTransition);
    }

    [Fact]
    public void Reasons_AreRequiredForCancelAndReturn()
    {
        Should.Throw<ArgumentException>(() => Order.Place(Placement()).CancelByCustomer(CustomerId, " ", Later));
        Should.Throw<ArgumentException>(() => Order.Place(Placement()).CancelByAdmin(AdminId, "", Later));
        Should.Throw<ArgumentException>(() => OrderIn(OrderStatus.Delivered).Return(AdminId, new string('x', 301), Later.AddDays(1)));
        Should.Throw<ArgumentException>(() => Order.Place(Placement()).ChangeStatusByAdmin(OrderStatus.Confirmed, AdminId, new string('x', 301), Later));
    }

    [Fact]
    public void AggregatedLines_SumPerVariantInAscendingIdOrder()
    {
        var order = Order.Place(Placement(b =>
        {
            b.Lines.Add(new OrderLineData(1, VariantA, Guid.CreateVersion7(), "جبنة", "٢٥٠ جم", "CHE-250", null, 4500, null, 1, 4500, 0));
            b.Lines.Add(new OrderLineData(2, VariantB, Guid.CreateVersion7(), "لبن", "١ لتر", "MLK-1L", null, 3500, null, 3, 10500, 0));
            b.Subtotal = 21400;
            b.Total = 22684;
        }));

        order.AggregatedLines().ShouldBe([(VariantA, 1), (VariantB, 5)]);
    }

    [Fact]
    public void ClearTransitions_EmptiesTheList()
    {
        var order = OrderIn(OrderStatus.Confirmed);

        order.ClearTransitions();

        order.Transitions.ShouldBeEmpty();
    }

    [Fact]
    public void OrderTransition_PublishesTheEventKindsOf05Section6()
    {
        new OrderTransition(OrderStatus.Pending, OrderStatus.Confirmed, OrderActorType.Admin, Later).IsDelivery.ShouldBeFalse();
        new OrderTransition(OrderStatus.OutForDelivery, OrderStatus.Delivered, OrderActorType.Admin, Later).IsDelivery.ShouldBeTrue();
        new OrderTransition(OrderStatus.Pending, OrderStatus.Cancelled, OrderActorType.Customer, Later).IsCancellation.ShouldBeTrue();
        new OrderTransition(OrderStatus.Delivered, OrderStatus.Returned, OrderActorType.Admin, Later).IsReturn.ShouldBeTrue();
        new OrderTransition(OrderStatus.Delivered, OrderStatus.Returned, OrderActorType.Admin, Later).IsCancellation.ShouldBeFalse();
    }

    [Fact]
    public void Anonymize_RewritesTheSnapshots()
    {
        var order = Order.Place(Placement());

        order.Anonymize("deleted:x");

        order.CustomerName.ShouldBe(Order.DeletedCustomerName);
        order.CustomerPhone.ShouldBe("deleted:x");
        order.Notes.ShouldBeNull();
        order.DeliveryAddress.ShouldBe(new DeliveryAddressSnapshot(null, "القاهرة", "مدينة نصر", null, null, null, null, null, null, null));
        order.Total.ShouldBe(7684);
    }

    [Fact]
    public void DeliveryAddress_Anonymized_KeepsOnlyGovernorateAndArea() =>
        Address().Anonymized().ShouldBe(new DeliveryAddressSnapshot(null, "القاهرة", "مدينة نصر", null, null, null, null, null, null, null));

    private static Order OrderIn(OrderStatus status)
    {
        var order = Order.Place(Placement());
        var at = Later;
        foreach (var step in new[] { OrderStatus.Confirmed, OrderStatus.Preparing, OrderStatus.OutForDelivery, OrderStatus.Delivered })
        {
            if (order.Status == status)
            {
                break;
            }

            if (status == OrderStatus.Cancelled)
            {
                order.CancelByAdmin(AdminId, "إلغاء", at);
                break;
            }

            order.ChangeStatusByAdmin(step, AdminId, null, at = at.AddMinutes(1));
        }

        if (status == OrderStatus.Returned)
        {
            order.Return(AdminId, "مرتجع", at.AddMinutes(1));
        }

        order.Status.ShouldBe(status);
        return order;
    }
}
