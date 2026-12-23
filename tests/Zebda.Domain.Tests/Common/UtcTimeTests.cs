using Zebda.Domain.Common;

namespace Zebda.Domain.Tests.Common;

public class UtcTimeTests
{
    private static readonly DateTimeOffset Moment = new(2026, 12, 25, 10, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(0)]
    [InlineData(120)]
    [InlineData(-330)]
    public void ToStored_IsTheSameMomentInUtc(int offsetMinutes)
    {
        var stored = UtcTime.ToStored(Moment.ToOffset(TimeSpan.FromMinutes(offsetMinutes)));

        stored.ShouldBe(Moment);
        stored.Offset.ShouldBe(TimeSpan.Zero);
    }

    /// <summary>A tick is 100 ns. The rest is cut, not rounded, so a date never moves into the next microsecond.</summary>
    [Theory]
    [InlineData(1_234_567, 1_234_560)]
    [InlineData(1_234_560, 1_234_560)]
    [InlineData(9_999_999, 9_999_990)]
    [InlineData(1, 0)]
    public void ToStored_CutsToMicroseconds(long ticks, long expected) =>
        UtcTime.ToStored(Moment.AddTicks(ticks)).ShouldBe(Moment.AddTicks(expected));

    /// <summary>A missing date is <c>default</c> and has its own error, so it must stay recognisable.</summary>
    [Fact]
    public void ToStored_KeepsAMissingDate() => UtcTime.ToStored(default).ShouldBe(default);
}
