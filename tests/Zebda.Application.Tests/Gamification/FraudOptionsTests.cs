using System.ComponentModel.DataAnnotations;
using Zebda.Application.Gamification.Groups;
using Zebda.Domain.Gamification.Evaluation;

namespace Zebda.Application.Tests.Gamification;

public sealed class FraudOptionsTests
{
    [Fact]
    public void Defaults_AreThoseOfTheRules() => new FraudOptions().ToLimits().ShouldBe(new FraudLimits(3, 5, 2));

    [Fact]
    public void ToLimits_KeepsEachValue() =>
        new FraudOptions { MaxAccountsPerDevice = 7, MaxWebJoinsPerIp = 8, SignalsToFlag = 9 }.ToLimits().ShouldBe(new FraudLimits(7, 8, 9));

    [Theory]
    [InlineData(1, true)]
    [InlineData(1000, true)]
    [InlineData(0, false)]
    [InlineData(1001, false)]
    public void EachLimit_Is1To1000(int value, bool valid)
    {
        FraudOptions[] options = [new() { MaxAccountsPerDevice = value }, new() { MaxWebJoinsPerIp = value }, new() { SignalsToFlag = value }];

        options.ShouldAllBe(o => Validator.TryValidateObject(o, new ValidationContext(o), null, true) == valid);
    }
}
