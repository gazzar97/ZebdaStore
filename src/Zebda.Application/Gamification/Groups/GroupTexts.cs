using Zebda.Domain.Gamification.Campaigns;
using Zebda.Domain.Gamification.Evaluation;
using Zebda.Domain.Gamification.Groups;

namespace Zebda.Application.Gamification.Groups;

/// <summary>
/// What a group says to its people. The names and <see cref="NoReward"/> wait for the owner (P5 spec Q22 a, e): an answer changes one
/// constant here. The texts of line issues are in <see cref="GroupIssueTexts"/>.
/// </summary>
internal static class GroupTexts
{
    /// <summary>The organiser without a usable first name.</summary>
    public const string OrganiserName = "صاحب الطلب";

    /// <summary>A friend without a usable first name.</summary>
    public const string MemberName = "صديق";

    /// <summary>For members (D-075). It names no reason, because the reason is about the organiser.</summary>
    public const string NoReward = "الطلب الجماعي ده مفيهوش مكافأة، ولسه ممكن إضافة منتجات";

    /// <summary>For the organiser: a tier is reached, but its discount is 0.</summary>
    public const string RewardNotAdded = "المكافأة لا تُضاف الآن، لأن الخصومات الحالية أفضل لك أو وصلت للحد الأقصى";

    public const string NewCustomersOnly = "العرض للعملاء الجدد فقط";
    public const string TemplateUnavailable = "منتجات صاحب الطلب غير متاحة حالياً";
    public const string NotEligible = "غير مؤهل لهذا العرض";

    public static string Name(GroupMemberRole role, string? firstName) =>
        !string.IsNullOrWhiteSpace(firstName) ? firstName
        : role == GroupMemberRole.Organiser ? OrganiserName
        : MemberName;

    /// <summary>
    /// The organiser and the friend read the same text. Only reasons that say nothing about fraud checks, limits, accounts or other
    /// people have their own; a new reason gets the general one until somebody decides otherwise.
    /// </summary>
    public static GroupMemberQualification Qualification(MemberEvaluation member, ParticipationRule rule) => member.Reason switch
    {
        null => new(GroupQualification.Qualifies, null),
        DisqualificationReason.ParticipationNotMet => new(GroupQualification.NotYet, Missing(rule, member.Missing)),
        DisqualificationReason.HasDeliveredOrder or DisqualificationReason.CountedBefore => new(GroupQualification.NotEligible, NewCustomersOnly),
        DisqualificationReason.TemplateUnavailable => new(GroupQualification.NotEligible, TemplateUnavailable),
        _ => new(GroupQualification.NotEligible, NotEligible),
    };

    private static string Missing(ParticipationRule rule, long missing) => rule switch
    {
        ParticipationRule.MinMemberSubtotal => $"أضف منتجات بقيمة {CampaignSummary.Money(missing)} أخرى",
        ParticipationRule.EligibleProducts => $"أضف {ArabicCount.Pieces(checked((int)missing))} أخرى من المنتجات المختارة",
        _ => $"ناقص {ArabicCount.Products(checked((int)missing))} من منتجات صاحب الطلب أو كمياتها",
    };
}
