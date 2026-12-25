using Zebda.Application.Identity.Contracts;

namespace Zebda.Application.Tests.Identity;

/// <summary>P5 B3b: what the people of a group see of each other's names.</summary>
public sealed class CustomerFirstNameTests
{
    [Theory]
    [InlineData("سارة", "سارة")]
    [InlineData("أحمد علي حسن", "أحمد")]
    [InlineData("عبد الرحمن محمد", "عبد الرحمن")]
    [InlineData("أبو بكر علي", "أبو بكر")]
    [InlineData("ابو بكر علي", "ابو بكر")]
    [InlineData("أم كلثوم إبراهيم", "أم كلثوم")]
    [InlineData("ام كلثوم إبراهيم", "ام كلثوم")]
    [InlineData("أبو عبد الله محمد", "أبو عبد الله")]
    [InlineData("عبد رب النبي محمد", "عبد رب النبي")]
    [InlineData("عبدالله علي", "عبدالله")] // written as one word
    [InlineData("محمد عبد الرحمن", "محمد")] // only a start can be half a name
    [InlineData("محمد عبد", "محمد")]
    [InlineData("نور الدين محمد", "نور")] // a name by itself
    [InlineData("عبد", "عبد")] // the name ends there
    [InlineData("أم", "أم")]
    [InlineData("أبو عبد", "أبو عبد")]
    [InlineData("  منى   أحمد ", "منى")]
    [InlineData("  أبو   عبد   الله ", "أبو عبد الله")]
    [InlineData("عميل محذوف", "عميل محذوف")]
    [InlineData("عميل محذوف علي", "عميل")] // a name that only starts like it
    [InlineData("", "")]
    [InlineData("   ", "")]
    [InlineData(null, "")]
    public void Of_IsTheShortestStart_ThatIsAName(string? fullName, string expected) => CustomerFirstName.Of(fullName).ShouldBe(expected);

    /// <summary>08 §8: whatever a customer typed as the name, other people never see a phone number or a piece of one.</summary>
    [Theory]
    [InlineData("01012345678")]
    [InlineData("0223456")] // seven digits
    [InlineData("٠١٠١٢٣٤٥٦٧٨")]
    [InlineData("۰۱۰۱۲۳۴۵۶۷۸")] // Persian keyboard
    [InlineData("٠١٠12345678")]
    [InlineData("010 1234 5678")]
    [InlineData("٠١٠ ١٢٣٤ ٥٦٧٨")]
    [InlineData("010\u00A01234\u00A05678")] // spaces that do not break
    [InlineData("0 1 0 1 2 3 4 5 6 7 8")]
    [InlineData("010-1234-5678")]
    [InlineData("010-12 345678")]
    [InlineData("010 - 1234 - 5678")]
    [InlineData("(010) 12345678")]
    [InlineData("+20 101 234 5678")]
    [InlineData("+ 20 1012345678")]
    [InlineData("+٢٠١٠١٢٣٤٥٦٧٨ أحمد")]
    [InlineData("010 أحمد 12345678")]
    [InlineData("أحمد010 12345678")]
    [InlineData("عبد 01012345678")]
    [InlineData("أبو عبد 010 1234 5678")]
    public void Of_IsEmpty_ForAPhoneNumber(string fullName) => CustomerFirstName.Of(fullName).ShouldBeEmpty();

    /// <summary>A number after the name is left out like every later word, and a few digits are no phone number.</summary>
    [Theory]
    [InlineData("أحمد 01012345678", "أحمد")]
    [InlineData("عبد الرحمن 010 1234 5678", "عبد الرحمن")]
    [InlineData("محمد2 علي", "محمد2")]
    [InlineData("محمد 123456", "محمد")]
    [InlineData("123456 علي", "123456")] // six digits
    public void Of_KeepsANameBesideDigits(string fullName, string expected) => CustomerFirstName.Of(fullName).ShouldBe(expected);
}
