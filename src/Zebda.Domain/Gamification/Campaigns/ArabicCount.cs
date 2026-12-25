using System.Globalization;

namespace Zebda.Domain.Gamification.Campaigns;

/// <summary>
/// Counted nouns in Egyptian Arabic with Western digits (13 §10): one and two have their own form, 3–10 of each hundred
/// take the plural, everything else the singular (<c>11 يوم</c>, <c>103 أيام</c>).
/// </summary>
public static class ArabicCount
{
    public static string Friends(int count) => Of(count, "صديق واحد", "صديقين", "أصدقاء", "صديق");

    public static string Days(int count) => Of(count, "يوم واحد", "يومين", "أيام", "يوم");

    public static string Hours(int count) => Of(count, "ساعة واحدة", "ساعتين", "ساعات", "ساعة");

    public static string Minutes(int count) => Of(count, "دقيقة واحدة", "دقيقتين", "دقائق", "دقيقة");

    public static string Pieces(int count) => Of(count, "قطعة واحدة", "قطعتين", "قطع", "قطعة");

    public static string Products(int count) => Of(count, "منتج واحد", "منتجين", "منتجات", "منتج");

    public static string Times(int count) => Of(count, "مرة واحدة", "مرتين", "مرات", "مرة");

    public static string GroupOrders(int count) => Of(count, "طلب جماعي واحد", "طلبين جماعيين", "طلبات جماعية", "طلب جماعي");

    private static string Of(int count, string one, string two, string plural, string singular) => count switch
    {
        1 => one,
        2 => two,
        _ => string.Create(CultureInfo.InvariantCulture, $"{count} {(count % 100 is >= 3 and <= 10 ? plural : singular)}"),
    };
}
