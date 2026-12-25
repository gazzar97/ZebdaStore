using System.Globalization;
using Zebda.Application.Pricing.Contracts;

namespace Zebda.Application.Gamification.Groups;

/// <summary>
/// The messages of line issues in a group (D-076). The issue comes from the total of the variant, so every line of it shows the same
/// text. The codes stay those of the cart.
/// </summary>
internal static class GroupIssueTexts
{
    public const string Unavailable = "هذا المنتج غير متاح حالياً، احذفه من السلة";
    public const string OutOfStock = "نفدت الكمية من هذا المنتج حالياً، احذفه من السلة";
    public const string InsufficientStock = "إجمالي الكمية في الطلب الجماعي غير متوفر حالياً، قلّل الكمية أو احذف المنتج";

    public static string MaxPerOrder(int? max) =>
        string.Create(CultureInfo.InvariantCulture, $"إجمالي الكمية في الطلب الجماعي أكبر من الحد المسموح لهذا المنتج ({max})");

    /// <summary>Stock problems share one code, so the availability tells them apart; an available line with an issue is over its maximum.</summary>
    public static QuoteLineInput Apply(QuoteLineInput line) => line.Issue is null
        ? line
        : line with
        {
            Issue = line.Issue with
            {
                Message = line.Availability switch
                {
                    LineAvailability.Unavailable => Unavailable,
                    LineAvailability.OutOfStock => OutOfStock,
                    LineAvailability.InsufficientStock => InsufficientStock,
                    _ => MaxPerOrder(line.MaxPerOrder),
                },
            },
        };
}
