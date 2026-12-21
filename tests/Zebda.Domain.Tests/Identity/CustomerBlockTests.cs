using Zebda.Domain.Common;
using Zebda.Domain.Identity;

namespace Zebda.Domain.Tests.Identity;

/// <summary>P4 Part B (B6): admin block/unblock rules of 05 §3.1 and 06 §3.4 (D-054).</summary>
public class CustomerBlockTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 10, 0, 0, TimeSpan.Zero);

    private static Customer New() => Customer.Register(PhoneNumber.Parse("01001234567").Value, SignupChannel.App, Now.AddDays(-10));

    private static Customer PendingDeletion()
    {
        var customer = New();
        customer.RequestDeletion(Now.AddDays(-1)).IsSuccess.ShouldBeTrue();
        return customer;
    }

    private static Customer Deleted()
    {
        var customer = New();
        customer.RequestDeletion(Now.AddDays(-31)).IsSuccess.ShouldBeTrue();
        customer.Anonymize(Now).ShouldBeTrue();
        return customer;
    }

    [Fact]
    public void Block_OfAnActiveCustomer_BlocksWithTheTrimmedReason()
    {
        var customer = New();

        var result = customer.Block("  عميل مسيء  ", Now);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBeTrue();
        customer.Status.ShouldBe(CustomerStatus.Blocked);
        customer.BlockedReason.ShouldBe("عميل مسيء");
        customer.UpdatedAt.ShouldBe(Now);
    }

    [Fact]
    public void Block_Again_IsANoOp_AndKeepsTheFirstReason()
    {
        var customer = New();
        customer.Block("السبب الأول", Now);

        var result = customer.Block("سبب آخر", Now.AddHours(1));

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBeFalse();
        customer.Status.ShouldBe(CustomerStatus.Blocked);
        customer.BlockedReason.ShouldBe("السبب الأول");
        customer.UpdatedAt.ShouldBe(Now);
    }

    [Fact]
    public void Unblock_OfABlockedCustomer_ActivatesAndClearsTheReason()
    {
        var customer = New();
        customer.Block("سبب", Now);

        var result = customer.Unblock(Now.AddHours(2));

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBeTrue();
        customer.Status.ShouldBe(CustomerStatus.Active);
        customer.BlockedReason.ShouldBeNull();
        customer.UpdatedAt.ShouldBe(Now.AddHours(2));
    }

    [Fact]
    public void Unblock_OfAnActiveCustomer_IsANoOp()
    {
        var customer = New();
        var updatedAt = customer.UpdatedAt;

        var result = customer.Unblock(Now);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBeFalse();
        customer.Status.ShouldBe(CustomerStatus.Active);
        customer.UpdatedAt.ShouldBe(updatedAt);
    }

    public static TheoryData<string> NotActiveOrBlocked => new() { nameof(PendingDeletion), nameof(Deleted) };

    private static Customer InState(string state) => state == nameof(PendingDeletion) ? PendingDeletion() : Deleted();

    [Theory]
    [MemberData(nameof(NotActiveOrBlocked))]
    public void Block_OfAPendingDeletionOrDeletedCustomer_IsAnInvalidTransition_AndChangesNothing(string state)
    {
        var customer = InState(state);
        var status = customer.Status;
        var updatedAt = customer.UpdatedAt;

        var result = customer.Block("سبب", Now.AddDays(1));

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(IdentityErrors.StatusTransitionInvalid);
        customer.Status.ShouldBe(status);
        customer.BlockedReason.ShouldBeNull();
        customer.UpdatedAt.ShouldBe(updatedAt);
    }

    [Theory]
    [MemberData(nameof(NotActiveOrBlocked))]
    public void Unblock_OfAPendingDeletionOrDeletedCustomer_IsAnInvalidTransition(string state)
    {
        var customer = InState(state);
        var status = customer.Status;

        var result = customer.Unblock(Now.AddDays(1));

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(IdentityErrors.StatusTransitionInvalid);
        customer.Status.ShouldBe(status);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Block_WithoutAReason_IsAProgrammingError(string? reason) =>
        Should.Throw<ArgumentException>(() => New().Block(reason!, Now));

    [Fact]
    public void Block_WithAReasonOverTheLimit_IsAProgrammingError()
    {
        New().Block(new string('س', Customer.MaxBlockedReasonLength), Now).IsSuccess.ShouldBeTrue();
        Should.Throw<ArgumentException>(() => New().Block(new string('س', Customer.MaxBlockedReasonLength + 1), Now));
    }

    [Fact]
    public void StatusTransitionInvalid_IsThe06Conflict()
    {
        IdentityErrors.StatusTransitionInvalid.Code.ShouldBe("customer.status_transition_invalid");
        IdentityErrors.StatusTransitionInvalid.Title.ShouldBe("لا يمكن تغيير حالة هذا العميل");
        IdentityErrors.StatusTransitionInvalid.Type.ShouldBe(ErrorType.Conflict);
    }

    [Fact]
    public void BlockedCustomer_CannotRequestDeletion_AndIsNotAnonymised()
    {
        var customer = New();
        customer.Block("سبب", Now);

        customer.RequestDeletion(Now).Error.ShouldBe(IdentityErrors.CustomerBlocked);
        customer.Anonymize(Now.AddDays(40)).ShouldBeFalse();
    }
}
