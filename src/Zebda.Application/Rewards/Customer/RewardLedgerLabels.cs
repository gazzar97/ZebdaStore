using Zebda.Domain.Rewards;

namespace Zebda.Application.Rewards.Customer;

/// <summary>The only source of the Arabic labels of the customer's credit history (06 §2.2).</summary>
public static class RewardLedgerLabels
{
    /// <summary>An adjustment never shows the staff reason.</summary>
    public static string For(RewardEntryType type, RewardEntryState state) => type switch
    {
        RewardEntryType.Earned => "مكافأة طلب جماعي",
        RewardEntryType.Spent => "استخدام رصيد في طلب",
        RewardEntryType.SpendReversed => "رجوع رصيد من طلب",
        RewardEntryType.Reversed when state == RewardEntryState.Pending => "إلغاء مكافأة لم تُضف بعد",
        RewardEntryType.Reversed => "سحب مكافأة بعد إرجاع الطلب",
        RewardEntryType.Expired => "رصيد انتهت صلاحيته",
        RewardEntryType.Adjustment => "تعديل من خدمة العملاء",
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown ledger entry type."),
    };
}
