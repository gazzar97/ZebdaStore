using System.ComponentModel.DataAnnotations;
using Zebda.Domain.Gamification.Evaluation;

namespace Zebda.Application.Gamification.Groups;

/// <summary>Limits of the fraud checks of a group (08 §4.3).</summary>
public sealed class FraudOptions
{
    public const string SectionName = "Gamification:Fraud";

    /// <summary>More customer accounts than this on a member's phone in 30 days: the member does not count.</summary>
    [Range(1, 1000)]
    public int MaxAccountsPerDevice { get; set; } = FraudLimits.Default.MaxAccountsPerDevice;

    /// <summary>More web joins than this from one IP in 10 minutes: the group is flagged, the members still count (D-071).</summary>
    [Range(1, 1000)]
    public int MaxWebJoinsPerIp { get; set; } = FraudLimits.Default.MaxWebJoinsPerIp;

    /// <summary>This many signals flag the group for review.</summary>
    [Range(1, 1000)]
    public int SignalsToFlag { get; set; } = FraudLimits.Default.SignalsToFlag;

    public FraudLimits ToLimits() => new(MaxAccountsPerDevice, MaxWebJoinsPerIp, SignalsToFlag);
}
