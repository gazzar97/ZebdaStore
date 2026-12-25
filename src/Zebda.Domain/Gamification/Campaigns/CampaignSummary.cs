using System.Globalization;

namespace Zebda.Domain.Gamification.Campaigns;

/// <summary>The rules in plain Arabic, one part per line. Only for rules without errors; integer arithmetic only.</summary>
public static class CampaignSummary
{
    public static string Of(CampaignRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);

        var lines = new List<string>
        {
            Friend(rules.Participation, rules.Eligibility.Invitees),
            Organiser(rules.OrganiserReward, rules.Group.MaxMembers),
            $"الحد الأقصى لمكافأة صاحب الطلب {Money(rules.OrganiserReward.MaxAmount)} لكل طلب جماعي.",
            Invitee(rules.InviteeReward),
            $"مدة الطلب الجماعي {Duration(rules.Group.JoinWindowMinutes)}، وينضم إليه {ArabicCount.Friends(rules.Group.MaxMembers)} كحد أقصى.",
            rules.Group.MaxMemberSubtotal is { } cap ? $"الحد الأقصى لقيمة منتجات كل صديق {Money(cap)}." : "لا يوجد حد أقصى لقيمة منتجات كل صديق.",
            Checkout(rules.Group.MinQualifyingMembersToCheckout),
            Limits(rules.Eligibility, rules.InviteeReward is { Enabled: true }),
            Stacking(rules.OrganiserReward.Kind, rules.Stackable),
        };

        return string.Join('\n', lines);
    }

    /// <summary>What a friend must do to count.</summary>
    public static string Friend(ParticipationRules participation, InviteeEligibility invitees)
    {
        ArgumentNullException.ThrowIfNull(participation);

        var who = invitees == InviteeEligibility.NewCustomersOnly
            ? "كل صديق جديد (ليس له طلب تم توصيله ولم يُحسب في طلب جماعي سابق)"
            : "كل صديق";
        var what = participation.Rule switch
        {
            ParticipationRule.MinMemberSubtotal => $"يضيف منتجات بقيمة {Money(participation.MinMemberSubtotal)} على الأقل",
            ParticipationRule.EligibleProducts => $"يضيف {ArabicCount.Pieces(participation.MinEligibleQuantity)} على الأقل من المنتجات المختارة",
            _ => "يضيف نفس منتجات صاحب الطلب وبنفس الكميات على الأقل",
        };
        return $"{who} {what} يُحسب في المكافأة.";
    }

    /// <summary>What the organiser gets; the last tier is «or more» unless it already needs every friend.</summary>
    public static string Organiser(OrganiserReward reward, int maxMembers)
    {
        ArgumentNullException.ThrowIfNull(reward);

        var basis = reward.ValueType != RewardValueType.Percent
            ? string.Empty
            : reward.Basis == RewardBasis.GroupSubtotal ? " من قيمة الطلب الجماعي بعد الخصومات الأخرى" : " من قيمة منتجاته بعد الخصومات الأخرى";
        var tiers = string.Join("، ", reward.Tiers.Select(t => $"{Value(reward.ValueType, t.Value)} مع {ArabicCount.Friends(t.QualifyingMembers)}"));
        if (reward.Tiers[^1].QualifyingMembers < maxMembers)
        {
            tiers += " أو أكثر";
        }

        var text = reward.Kind == OrganiserRewardKind.Instant
            ? $"يحصل صاحب الطلب على خصم فوري{basis}: {tiers}."
            : $"يحصل صاحب الطلب بعد توصيل الطلب على رصيد مكافآت{basis}: {tiers}. الرصيد صالح لمدة {ArabicCount.Days(reward.CreditExpiryDays)}.";
        return reward.Tiers.Count > 1 ? $"{text} تُطبق أعلى شريحة فقط." : text;
    }

    /// <summary>One tier in a few words: <c>خصم 5%</c>, <c>رصيد مكافآت 50 جنيه</c>.</summary>
    public static string Tier(OrganiserReward reward, RewardTier tier)
    {
        ArgumentNullException.ThrowIfNull(reward);
        ArgumentNullException.ThrowIfNull(tier);

        return $"{(reward.Kind == OrganiserRewardKind.Instant ? "خصم" : "رصيد مكافآت")} {Value(reward.ValueType, tier.Value)}";
    }

    /// <summary>What each counted friend gets.</summary>
    public static string Invitee(InviteeReward? reward) => reward is not { Enabled: true }
        ? "لا توجد مكافأة للأصدقاء."
        : $"كل صديق محسوب يحصل بعد توصيل الطلب على رصيد مكافآت {Value(reward.ValueType, reward.Value)}{(reward.ValueType == RewardValueType.Percent ? " من قيمة منتجاته" : string.Empty)}، صالح لمدة {ArabicCount.Days(reward.CreditExpiryDays)}.";

    /// <summary><see cref="Invitee"/>, or <c>null</c> when friends get nothing.</summary>
    public static string? InviteeOrNull(InviteeReward? reward) => reward is { Enabled: true } ? Invitee(reward) : null;

    /// <summary>In whole days, else whole hours, else minutes.</summary>
    public static string Duration(int minutes) =>
        minutes % (24 * 60) == 0 ? ArabicCount.Days(minutes / (24 * 60))
        : minutes % 60 == 0 ? ArabicCount.Hours(minutes / 60)
        : ArabicCount.Minutes(minutes);

    /// <summary><c>1,000 جنيه</c>, <c>50.50 جنيه</c>.</summary>
    public static string Money(long piastres)
    {
        var fraction = piastres % 100;
        return string.Create(CultureInfo.InvariantCulture, $"{piastres / 100:N0}{(fraction == 0 ? string.Empty : $".{fraction:D2}")} جنيه");
    }

    /// <summary><c>5%</c>, <c>12.5%</c>, <c>0.01%</c>.</summary>
    public static string Percent(long basisPoints)
    {
        var fraction = basisPoints % 100;
        var decimals = fraction == 0 ? string.Empty : "." + fraction.ToString("D2", CultureInfo.InvariantCulture).TrimEnd('0');
        return string.Create(CultureInfo.InvariantCulture, $"{basisPoints / 100}{decimals}%");
    }

    private static string Value(RewardValueType type, long value) => type == RewardValueType.Percent ? Percent(value) : Money(value);

    private static string Checkout(int minimum) => minimum == 0
        ? "يمكن تأكيد الطلب بدون أصدقاء محسوبين، لكن بدون مكافأة."
        : string.Create(CultureInfo.InvariantCulture, $"عدد الأصدقاء المحسوبين المطلوب لتأكيد الطلب: {minimum} على الأقل.");

    /// <summary>Over the organiser's limit the friends earn nothing either (D-068).</summary>
    private static string Limits(EligibilityRules rules, bool friendsAreRewarded) =>
        $"مكافأة صاحب الطلب على {ArabicCount.GroupOrders(rules.MaxRewardedGroupsPerOrganiser)} كحد أقصى خلال {ArabicCount.Days(rules.PeriodDays)}."
        + (friendsAreRewarded ? " إذا وصل لهذا الحد، لا يحصل هو ولا أصدقاؤه على مكافأة حتى تمر هذه المدة على أقدم طلب تمت مكافأته." : string.Empty)
        + $" لا يُحسب نفس الشخصين معاً أكثر من {ArabicCount.Times(rules.MaxTimesSamePairRewarded)} خلال الحملة.";

    /// <summary>Credit does not change the order, so <c>stackable</c> says nothing about it (D-070).</summary>
    private static string Stacking(OrganiserRewardKind kind, bool stackable) =>
        kind == OrganiserRewardKind.Credit ? "يمكن الجمع بين رصيد المكافآت والعروض وأكواد الخصم."
        : stackable ? "يمكن جمع المكافأة مع العروض وأكواد الخصم، في حدود سقف الخصومات العام."
        : "لا تُجمع المكافأة مع العروض أو أكواد الخصم، ويُطبق الأفضل للعميل.";
}
