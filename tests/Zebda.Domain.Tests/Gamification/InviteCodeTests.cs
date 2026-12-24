using Zebda.Domain.Gamification.Groups;

namespace Zebda.Domain.Tests.Gamification;

public class InviteCodeTests
{
    [Fact]
    public void Alphabet_IsCrockfordBase32()
    {
        InviteCode.Alphabet.Length.ShouldBe(32);
        InviteCode.Alphabet.Distinct().Count().ShouldBe(32);
        InviteCode.Alphabet.ShouldBe(string.Concat("0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ".Except("ILOU")));
    }

    [Theory]
    [InlineData("7K3M9QXZ", "7K3M9QXZ")]
    [InlineData("7k3m9qxz", "7K3M9QXZ")]
    [InlineData("  7K3M9QXZ\t", "7K3M9QXZ")]
    [InlineData("OoIiLl00", "00111100")]
    [InlineData("7K3M9QX", null)]
    [InlineData("7K3M9QXZ0", null)]
    [InlineData("7K3M 9QX", null)]
    [InlineData("7K3M9QXU", null)]
    [InlineData("7K3M-QXZ", null)]
    [InlineData("سلامعليك", null)]
    [InlineData("١٢٣٤٥٦٧٨", null)]
    [InlineData("7K3M9QX\0", null)]
    [InlineData("\07K3M9QXZ", null)]
    [InlineData("        ", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Normalize_GivesTheStoredForm_OrNull(string? input, string? expected) => InviteCode.Normalize(input).ShouldBe(expected);
}
