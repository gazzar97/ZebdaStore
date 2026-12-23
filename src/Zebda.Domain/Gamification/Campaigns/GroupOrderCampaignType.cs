using Zebda.Domain.Common;
using Zebda.Domain.Gamification.Evaluation;

namespace Zebda.Domain.Gamification.Campaigns;

/// <summary>Group orders: field rules of 08 §3.1–3.2 and 06 §3.5, and the Arabic summary.</summary>
public sealed class GroupOrderCampaignType : ICampaignType
{
    public const int MaxEligibleItems = 100;
    public const int MaxMembersLimit = 20;

    private const long MaxAmount = 100_000_000;
    private const int FullBp = 10_000;
    private const int MinWindowMinutes = 15;
    private const int MaxWindowMinutes = 7 * 24 * 60;

    /// <summary>A constant for the hint only: what a typical automatic promotion gives.</summary>
    private const int TypicalPromotionBp = 1000;

    private const string Participation = "rules.participation";
    private const string Eligibility = "rules.eligibility";
    private const string Group = "rules.group";
    private const string Organiser = "rules.organiserReward";
    private const string Invitee = "rules.inviteeReward";

    private const string InvalidValue = "القيمة غير صحيحة";
    private const string CreditDaysText = "صلاحية الرصيد يجب أن تكون بين 1 و3650 يوم";

    public CampaignType Type => CampaignType.GroupOrder;

    public CampaignRulesCheck Validate(CampaignRules rules, CampaignContext context)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(context);

        var errors = new Errors();
        if (rules.Version != CampaignRules.CurrentVersion)
        {
            errors.Add("rules.version", "إصدار قواعد الحملة غير مدعوم");
            return new(errors.List, []);
        }

        if (errors.Present(Participation, rules.Participation))
        {
            CheckParticipation(errors, rules.Participation);
        }

        if (errors.Present(Eligibility, rules.Eligibility))
        {
            CheckEligibility(errors, rules.Eligibility);
        }

        if (errors.Present(Group, rules.Group))
        {
            CheckGroup(errors, rules.Group, rules.Participation, context);
        }

        if (errors.Present(Organiser, rules.OrganiserReward))
        {
            CheckOrganiserReward(errors, rules.OrganiserReward, MembersLimit(rules.Group), context);
        }

        if (rules.InviteeReward is { } invitee)
        {
            errors.Defined($"{Invitee}.valueType", invitee.ValueType);
            CheckValue(errors, $"{Invitee}.value", invitee.ValueType, invitee.Value, invitee.Enabled ? context.MaxDiscountBp : null);
            errors.Range($"{Invitee}.creditExpiryDays", invitee.CreditExpiryDays, 1, 3650, CreditDaysText);
        }

        return new(errors.List, errors.List.Count == 0 ? Warnings(rules, context) : []);
    }

    public string Summarise(CampaignRules rules) => CampaignSummary.Of(rules);

    public GroupEvaluation Evaluate(GroupEvaluationInput input) => GroupEvaluator.Evaluate(input);

    private static void CheckParticipation(Errors errors, ParticipationRules rules)
    {
        errors.Defined($"{Participation}.rule", rules.Rule);
        errors.Range(
            $"{Participation}.minMemberSubtotal",
            rules.MinMemberSubtotal,
            rules.Rule == ParticipationRule.MinMemberSubtotal ? 1 : 0,
            MaxAmount,
            "الحد الأدنى لمنتجات الصديق يجب أن يكون أكبر من صفر ولا يزيد عن 1,000,000 جنيه");
        errors.Range($"{Participation}.minEligibleQuantity", rules.MinEligibleQuantity, 1, 999, "الكمية يجب أن تكون بين 1 و999");

        var isEligibleProducts = rules.Rule == ParticipationRule.EligibleProducts;
        foreach (var (path, ids) in new[] { ($"{Participation}.eligibleProductIds", rules.EligibleProductIds), ($"{Participation}.eligibleCategoryIds", rules.EligibleCategoryIds) })
        {
            if (!errors.Present(path, ids) || ids.Count == 0)
            {
                continue;
            }

            if (!isEligibleProducts)
            {
                // With an unknown rule nobody can say whether the lists belong there.
                if (Enum.IsDefined(rules.Rule))
                {
                    errors.Add(path, "هذه القاعدة لا تحتاج منتجات أو أقسام");
                }
            }
            else if (ids.Count > MaxEligibleItems)
            {
                errors.Add(path, "الحد الأقصى 100 عنصر");
            }
            else if (ids.Distinct().Count() != ids.Count)
            {
                errors.Add(path, "العنصر مكرر في الاختيار");
            }
        }

        if (isEligibleProducts && rules is { EligibleProductIds.Count: 0, EligibleCategoryIds.Count: 0 })
        {
            errors.Add($"{Participation}.eligibleProductIds", "اختر منتجاً أو قسماً واحداً على الأقل");
        }
    }

    private static void CheckEligibility(Errors errors, EligibilityRules rules)
    {
        errors.Defined($"{Eligibility}.invitees", rules.Invitees);
        errors.Range($"{Eligibility}.maxRewardedGroupsPerOrganiser", rules.MaxRewardedGroupsPerOrganiser, 1, 1000, "عدد الطلبات المكافأة يجب أن يكون بين 1 و1000");
        errors.Range($"{Eligibility}.periodDays", rules.PeriodDays, 1, 365, "المدة يجب أن تكون بين 1 و365 يوم");
        errors.Range($"{Eligibility}.maxTimesSamePairRewarded", rules.MaxTimesSamePairRewarded, 1, 1000, "عدد المرات يجب أن يكون بين 1 و1000");
    }

    private static void CheckGroup(Errors errors, GroupRules group, ParticipationRules? participation, CampaignContext context)
    {
        if (errors.Range($"{Group}.joinWindowMinutes", group.JoinWindowMinutes, MinWindowMinutes, MaxWindowMinutes, "مدة الطلب الجماعي يجب أن تكون بين 15 دقيقة و7 أيام")
            && context.Duration is { } duration
            && new TimeSpan(0, group.JoinWindowMinutes, 0) > duration)
        {
            errors.Add($"{Group}.joinWindowMinutes", "مدة الطلب الجماعي أطول من مدة الحملة");
        }

        errors.Range($"{Group}.maxMembers", group.MaxMembers, 1, MaxMembersLimit, "عدد الأصدقاء يجب أن يكون بين 1 و20");
        if (group.MaxMemberSubtotal is { } cap
            && errors.Range($"{Group}.maxMemberSubtotal", cap, 1, MaxAmount, "الحد الأقصى لمنتجات الصديق يجب أن يكون أكبر من صفر ولا يزيد عن 1,000,000 جنيه")
            && participation is { Rule: ParticipationRule.MinMemberSubtotal, MinMemberSubtotal: <= MaxAmount }
            && cap < participation.MinMemberSubtotal)
        {
            errors.Add($"{Group}.maxMemberSubtotal", "الحد الأقصى لمنتجات الصديق أقل من الحد الأدنى المطلوب منه");
        }

        errors.Range($"{Group}.minQualifyingMembersToCheckout", group.MinQualifyingMembersToCheckout, 0, MembersLimit(group), "العدد يجب أن يكون بين 0 والحد الأقصى للأصدقاء");
    }

    private static void CheckOrganiserReward(Errors errors, OrganiserReward reward, int membersLimit, CampaignContext context)
    {
        errors.Defined($"{Organiser}.kind", reward.Kind);
        errors.Defined($"{Organiser}.valueType", reward.ValueType);
        errors.Defined($"{Organiser}.basis", reward.Basis);
        errors.Range($"{Organiser}.maxAmount", reward.MaxAmount, 1, MaxAmount, "الحد الأقصى للمكافأة يجب أن يكون أكبر من صفر ولا يزيد عن 1,000,000 جنيه");
        errors.Range($"{Organiser}.creditExpiryDays", reward.CreditExpiryDays, 1, 3650, CreditDaysText);

        if (!errors.Present($"{Organiser}.tiers", reward.Tiers))
        {
            return;
        }

        if (reward.Tiers.Count == 0)
        {
            errors.Add($"{Organiser}.tiers", "أضف شريحة مكافأة واحدة على الأقل");
        }

        for (var i = 0; i < reward.Tiers.Count; i++)
        {
            var tier = reward.Tiers[i];
            var members = $"{Organiser}.tiers[{i}].qualifyingMembers";
            var value = $"{Organiser}.tiers[{i}].value";
            if (tier.QualifyingMembers < 1)
            {
                errors.Add(members, "عدد الأصدقاء يجب أن يكون 1 على الأقل");
            }

            if (i > 0 && tier.QualifyingMembers <= reward.Tiers[i - 1].QualifyingMembers)
            {
                errors.Add(members, "عدد الأصدقاء يجب أن يزيد من شريحة لأخرى");
            }

            if (tier.QualifyingMembers > membersLimit)
            {
                errors.Add(members, "عدد الأصدقاء أكبر من الحد الأقصى للأصدقاء في الطلب");
            }

            CheckValue(errors, value, reward.ValueType, tier.Value, context.MaxDiscountBp);
            if (i > 0 && tier.Value <= reward.Tiers[i - 1].Value)
            {
                errors.Add(value, "قيمة المكافأة يجب أن تزيد من شريحة لأخرى");
            }
        }
    }

    /// <param name="cap">The discount cap for percentages, or <c>null</c> when only the range counts.</param>
    private static void CheckValue(Errors errors, string path, RewardValueType type, long value, int? cap)
    {
        if (type == RewardValueType.Fixed)
        {
            errors.Range(path, value, 1, MaxAmount, "المبلغ يجب أن يكون أكبر من صفر ولا يزيد عن 1,000,000 جنيه");
        }
        else if (type == RewardValueType.Percent
            && errors.Range(path, value, 1, FullBp, "النسبة يجب أن تكون بين 0.01% و100%")
            && value > cap)
        {
            errors.Add(path, $"النسبة أكبر من سقف الخصومات الحالي ({CampaignSummary.Percent(cap.Value)})");
        }
    }

    private static List<string> Warnings(CampaignRules rules, CampaignContext context)
    {
        var warnings = new List<string>();
        var reward = rules.OrganiserReward;
        var top = reward.Tiers[^1].Value;
        if (reward is { Kind: OrganiserRewardKind.Instant, ValueType: RewardValueType.Percent } && rules.Stackable && top + TypicalPromotionBp > context.MaxDiscountBp)
        {
            warnings.Add($"أعلى شريحة مع عرض تلقائي معتاد (10%) تتجاوز سقف الخصومات ({CampaignSummary.Percent(context.MaxDiscountBp)})، وقد يحصل العميل على خصم أقل من المعلن");
        }

        if (rules.Participation.Rule == ParticipationRule.CopyOrganiserCart && rules.Group.MaxMemberSubtotal < context.MinOrder)
        {
            warnings.Add("الحد الأقصى لمنتجات الصديق أقل من الحد الأدنى للطلب، وقد لا يستطيع إضافة نفس منتجات صاحب الطلب");
        }

        if (reward.ValueType == RewardValueType.Fixed && top > reward.MaxAmount)
        {
            warnings.Add("أعلى شريحة أكبر من الحد الأقصى للمكافأة، فلن تُصرف كاملة");
        }

        return warnings;
    }

    /// <summary>The group's own maximum, or the general one when that is missing or wrong, so one mistake is reported once.</summary>
    private static int MembersLimit(GroupRules? group) => group?.MaxMembers is >= 1 and <= MaxMembersLimit and var max ? max : MaxMembersLimit;

    private sealed class Errors
    {
        public List<FieldError> List { get; } = [];

        public void Add(string path, string text) => List.Add(new(path, text));

        /// <summary>JSON can hold <c>null</c> where the type does not allow it.</summary>
        public bool Present(string path, object? part)
        {
            if (part is null)
            {
                Add(path, CampaignFields.RulesRequired);
            }

            return part is not null;
        }

        public void Defined<TEnum>(string path, TEnum value)
            where TEnum : struct, Enum
        {
            if (!Enum.IsDefined(value))
            {
                Add(path, InvalidValue);
            }
        }

        public bool Range(string path, long value, long min, long max, string text)
        {
            if (value >= min && value <= max)
            {
                return true;
            }

            Add(path, text);
            return false;
        }
    }
}
