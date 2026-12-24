using Zebda.Domain.Common;
using Zebda.Domain.Gamification.Groups;

namespace Zebda.Domain.Gamification;

/// <summary>
/// Error codes of group orders (06 §1.1, «Group, campaign and rewards error codes») with their Arabic titles. The codes at the end
/// belong to other modules; this module has its own copies, and a test keeps them equal.
/// </summary>
public static class GroupErrors
{
    /// <summary>The Problem Details member of the codes marked <b>G</b>, so the app can open that group.</summary>
    public const string GroupOrderIdExtension = "groupOrderId";

    /// <summary>Also for a caller who is not in the group.</summary>
    public static readonly Error NotFound =
        Error.NotFound("group.not_found", "الطلب الجماعي غير موجود");

    public static readonly Error Closed =
        Error.Conflict("group.closed", "الطلب الجماعي اتقفل");

    public static readonly Error Expired =
        Error.Conflict("group.expired", "انتهى وقت الطلب الجماعي");

    public static readonly Error Full =
        Error.Conflict("group.full", "الطلب الجماعي اكتمل عدده");

    /// <summary><b>G</b></summary>
    public static readonly Error AlreadyMember =
        Error.Conflict("group.already_member", "إنت منضم بالفعل للطلب الجماعي ده");

    /// <summary><b>G</b></summary>
    public static readonly Error AlreadyOpen =
        Error.Conflict("group.already_open", "عندك طلب جماعي مفتوح بالفعل");

    /// <summary><b>G</b></summary>
    public static readonly Error MemberOfOtherGroup =
        Error.Conflict("group.member_of_other_group", "إنت مشترك في طلب جماعي تاني مفتوح");

    /// <summary><b>G</b></summary>
    public static readonly Error OrganiserCannotJoin =
        Error.Conflict("group.organiser_cannot_join", "ده طلبك الجماعي، مش محتاج تنضم");

    public static readonly Error MemberRemoved =
        Error.Conflict("group.member_removed", "مش ممكن تنضم للطلب الجماعي ده تاني");

    public static readonly Error MemberSpendLimit =
        Error.Conflict("group.member_spend_limit", "وصلت للحد الأقصى لقيمة منتجاتك في الطلب الجماعي");

    public static readonly Error NotOrganiser =
        Error.Forbidden("group.not_organiser", "صاحب الطلب الجماعي بس يقدر يعمل ده");

    public static readonly Error OrganiserCannotLeave =
        Error.Conflict("group.organiser_cannot_leave", "مش ممكن تخرج من طلبك الجماعي، ممكن تلغيه");

    /// <summary>Checkout only.</summary>
    public static readonly Error NotEnoughMembers =
        Error.Conflict("group.not_enough_members", "لسه محتاج أصدقاء أكتر عشان تأكد الطلب");

    public static readonly Error CampaignNotActive =
        Error.Conflict("campaign.not_active", "العرض غير متاح حالياً");

    /// <summary>The rows of the 06 §1.1 table, in table order.</summary>
    public static IReadOnlyList<Error> All { get; } =
    [
        NotFound, Closed, Expired, Full, AlreadyMember, AlreadyOpen, MemberOfOtherGroup, OrganiserCannotJoin, MemberRemoved, MemberSpendLimit,
        NotOrganiser, OrganiserCannotLeave, NotEnoughMembers, CampaignNotActive,
    ];

    public static readonly Error CartEmpty =
        Error.Conflict("checkout.cart_empty", "سلتك فاضية، أضف منتجات الأول");

    public static readonly Error LineLimitReached =
        Error.Conflict("cart.line_limit_reached", "وصلت للحد الأقصى لعدد المنتجات في السلة");

    public static readonly Error CustomerBlocked =
        Error.Forbidden("customer.blocked", "تم إيقاف حسابك، تواصل مع خدمة العملاء");

    public static readonly Error Unauthorized =
        Error.Unauthorized("common.unauthorized", "يجب تسجيل الدخول أولاً");

    /// <summary><c>errors.quantity</c>.</summary>
    public static readonly Error QuantityOutOfRange = Error.ValidationField(
        GamificationErrors.ValidationFailedCode,
        GamificationErrors.ValidationFailedTitle,
        "quantity",
        $"الكمية يجب أن تكون بين {GroupOrder.MinQuantity} و{GroupOrder.MaxQuantity}");
}
