using Zebda.Admin.Components.Shared;

namespace Zebda.Admin.Tests;

/// <summary>S6: Cairo time-zone resolution and its fallback.</summary>
public sealed class AdminFormatTests
{
    [Fact]
    public void ResolveCairo_UsesTheSystemZone_WhenPresent()
    {
        var system = TimeZoneInfo.CreateCustomTimeZone("Africa/Cairo", TimeSpan.FromHours(2), "Cairo", "Cairo");

        var (zone, found) = AdminFormat.ResolveCairo(id => id == "Africa/Cairo" ? system : null);

        found.ShouldBeTrue();
        zone.ShouldBeSameAs(system);
    }

    [Fact]
    public void ResolveCairo_FallsBackToWindowsId()
    {
        var windows = TimeZoneInfo.CreateCustomTimeZone("Egypt Standard Time", TimeSpan.FromHours(2), "Egypt", "Egypt");

        AdminFormat.ResolveCairo(id => id == "Egypt Standard Time" ? windows : null).Found.ShouldBeTrue();
    }

    [Fact]
    public void ResolveCairo_WithoutTzData_UsesFixedUtcPlus2_AndReportsNotFound()
    {
        var (zone, found) = AdminFormat.ResolveCairo(_ => null);

        found.ShouldBeFalse();
        zone.BaseUtcOffset.ShouldBe(TimeSpan.FromHours(2));
    }

    [Fact]
    public void ThisHost_HasCairoTzData()
    {
        AdminFormat.CairoTimeZoneFound.ShouldBeTrue();
    }

    [Fact]
    public void CairoRange_IsHalfOpenUtc()
    {
        var (from, to) = AdminFormat.CairoRangeUtc(new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 10));

        from.ShouldBe(new DateTimeOffset(2026, 12, 9, 22, 0, 0, TimeSpan.Zero));
        to.ShouldBe(new DateTimeOffset(2026, 12, 10, 22, 0, 0, TimeSpan.Zero));
    }
}
