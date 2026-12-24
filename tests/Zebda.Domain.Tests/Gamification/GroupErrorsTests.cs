using Zebda.Domain.Cart;
using Zebda.Domain.Common;
using Zebda.Domain.Gamification;
using Zebda.Domain.Gamification.Groups;
using Zebda.Domain.Identity;
using Zebda.Domain.Ordering;

namespace Zebda.Domain.Tests.Gamification;

public class GroupErrorsTests
{
    /// <summary>06 §1.1, copied: codes and statuses in table order.</summary>
    [Fact]
    public void Codes_AreThoseOfTheTable() =>
        GroupErrors.All.Select(e => $"{e.Code} {e.Type}").ShouldBe(
        [
            "group.not_found NotFound", "group.closed Conflict", "group.expired Conflict", "group.full Conflict", "group.already_member Conflict",
            "group.already_open Conflict", "group.member_of_other_group Conflict", "group.organiser_cannot_join Conflict", "group.member_removed Conflict",
            "group.member_spend_limit Conflict", "group.not_organiser Forbidden", "group.organiser_cannot_leave Conflict",
            "group.not_enough_members Conflict", "campaign.not_active Conflict",
        ]);

    /// <summary>A module may not use the errors of another one, so the copies must not drift.</summary>
    [Fact]
    public void Copies_AreEqualToTheOriginals()
    {
        GroupErrors.CartEmpty.ShouldBe(CheckoutErrors.CartEmpty);
        GroupErrors.LineLimitReached.ShouldBe(CartErrors.LineLimitReached);
        GroupErrors.CustomerBlocked.ShouldBe(CheckoutErrors.CustomerBlocked);
        GroupErrors.CustomerBlocked.ShouldBe(IdentityErrors.CustomerBlocked);
        GroupErrors.Unauthorized.ShouldBe(CheckoutErrors.Unauthorized);
        Text(GroupErrors.QuantityOutOfRange).ShouldBe(Text(CartErrors.QuantityOutOfRange));
        (GroupOrder.MaxLinesPerMember, GroupOrder.MinQuantity, GroupOrder.MaxQuantity)
            .ShouldBe((Zebda.Domain.Cart.Cart.MaxLines, Zebda.Domain.Cart.Cart.MinQuantity, Zebda.Domain.Cart.Cart.MaxQuantity));
    }

    private static string Text(Error error) => $"{error.Code} {error.Title} {error.Type} {string.Join(';', error.FieldErrors!.Select(f => $"{f.Key}={string.Join(',', f.Value)}"))}";
}
