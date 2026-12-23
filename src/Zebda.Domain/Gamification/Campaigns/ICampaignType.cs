using Zebda.Domain.Common;
using Zebda.Domain.Gamification.Evaluation;

namespace Zebda.Domain.Gamification.Campaigns;

/// <summary>The behaviour of one <see cref="CampaignType"/> over its typed rules (04 §4.5).</summary>
public interface ICampaignType
{
    CampaignType Type { get; }

    CampaignRulesCheck Validate(CampaignRules rules, CampaignContext context);

    /// <summary>Arabic text, one rule per line; only for rules without errors.</summary>
    string Summarise(CampaignRules rules);

    /// <summary>Who counts and what the group earns (08 §4, §5); the rules in <paramref name="input"/> have no errors.</summary>
    GroupEvaluation Evaluate(GroupEvaluationInput input);
}

/// <summary>What the rules are checked against.</summary>
/// <param name="Duration"><c>null</c> when the dates themselves are wrong; then the join window is not compared.</param>
/// <param name="MaxDiscountBp">The current <c>discountCap</c> setting.</param>
/// <param name="MinOrder">The current minimum order in piastres.</param>
public sealed record CampaignContext(TimeSpan? Duration, int MaxDiscountBp, long MinOrder);

/// <summary>Errors block saving; warnings are hints and are given only when there are no errors.</summary>
public sealed record CampaignRulesCheck(IReadOnlyList<FieldError> Errors, IReadOnlyList<string> Warnings);
