using Zebda.Domain.Common;
using Zebda.Domain.Identity;

namespace Zebda.Domain.Tests.Identity;

/// <summary>AC 3: phone normalisation and masking.</summary>
public class PhoneNumberTests
{
    [Theory]
    [InlineData("01001234567")]
    [InlineData("+20 100 123 4567")]
    [InlineData("00201001234567")]
    [InlineData("٠١٠٠١٢٣٤٥٦٧")]
    [InlineData("۰۱۰۰۱۲۳۴۵۶۷")]
    [InlineData("201001234567")]
    [InlineData("+201001234567")]
    [InlineData("010-0123-4567")]
    [InlineData("‎0100 123 4567‏")]
    [InlineData("0100 1234567")]
    public void ValidInputs_NormaliseToE164(string input)
    {
        var result = PhoneNumber.Parse(input);

        result.IsSuccess.ShouldBeTrue();
        result.Value.E164.ShouldBe("+201001234567");
    }

    [Theory]
    [InlineData("01101234567", "+201101234567")]
    [InlineData("01201234567", "+201201234567")]
    [InlineData("01501234567", "+201501234567")]
    public void AllMobileOperatorPrefixes_AreAccepted(string input, string expected) =>
        PhoneNumber.Parse(input).Value.E164.ShouldBe(expected);

    [Theory]
    [InlineData("01301234567")]
    [InlineData("0100123456")]
    [InlineData("010012345678")]
    [InlineData("abc")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    [InlineData("+966501234567")]
    [InlineData("1001234567")]
    public void InvalidInputs_FailWithArabicValidationError(string? input)
    {
        var result = PhoneNumber.Parse(input);

        result.IsFailure.ShouldBeTrue();
        result.Error.Type.ShouldBe(ErrorType.Validation);
        result.Error.Code.ShouldBe("common.validation_failed");
        result.Error.FieldErrors!["phone"].ShouldBe([PhoneNumber.InvalidMessage]);
    }

    [Fact]
    public void Masked_HidesTheMiddleDigits_AndToStringNeverLeaksTheNumber()
    {
        var phone = PhoneNumber.Parse("01001234567").Value;

        phone.Masked.ShouldBe("+20 100 ••• 4567");
        phone.ToString().ShouldBe(phone.Masked);
        phone.ToString().ShouldNotContain("123");
    }
}
