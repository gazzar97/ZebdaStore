using System.Globalization;
using System.Text.Json;
using MudBlazor;
using MudBlazor.Utilities;
using Zebda.Admin.Components.Layout;
using Zebda.Tests.Shared;

namespace Zebda.Admin.Tests;

/// <summary>DS A4: <see cref="AdminTheme.Theme"/> follows every row of docs/13 §11.2, checked against <c>design/tokens.json</c>.</summary>
public sealed class AdminThemeTests
{
    private static readonly MudTheme Theme = AdminTheme.Theme;

    private static JsonElement Colors => DesignTokens.Section("color");

    private static JsonElement State => DesignTokens.Section("state");

    private static string Color(string key) => DesignTokens.Hex(Colors.GetProperty(key));

    private static string Rgba(string colorKey, string opacityKey)
    {
        var rgb = Convert.FromHexString(Color(colorKey).AsSpan(1));
        var alpha = State.GetProperty(opacityKey).GetDouble().ToString(CultureInfo.InvariantCulture);
        return $"rgba({rgb[0]},{rgb[1]},{rgb[2]},{alpha})";
    }

    public static TheoryData<string, string> PaletteRows => new()
    {
        { nameof(Palette.Primary), "primary" },
        { nameof(Palette.PrimaryContrastText), "onPrimary" },
        { nameof(Palette.Secondary), "secondary" },
        { nameof(Palette.SecondaryContrastText), "onSecondary" },
        { nameof(Palette.Tertiary), "tertiary" },
        { nameof(Palette.TertiaryContrastText), "onTertiary" },
        { nameof(Palette.Info), "info" },
        { nameof(Palette.InfoContrastText), "onInfo" },
        { nameof(Palette.Success), "success" },
        { nameof(Palette.SuccessContrastText), "onSuccess" },
        { nameof(Palette.Warning), "warning" },
        { nameof(Palette.WarningContrastText), "onWarning" },
        { nameof(Palette.Error), "error" },
        { nameof(Palette.ErrorContrastText), "onError" },
        { nameof(Palette.Dark), "inverseSurface" },
        { nameof(Palette.DarkContrastText), "onInverseSurface" },
        { nameof(Palette.Black), "onSurface" },
        { nameof(Palette.White), "surfaceContainerLowest" },
        { nameof(Palette.Background), "surface" },
        { nameof(Palette.BackgroundGray), "surfaceContainer" },
        { nameof(Palette.Surface), "surfaceContainerLow" },
        { nameof(Palette.AppbarBackground), "surface" },
        { nameof(Palette.AppbarText), "onSurface" },
        { nameof(Palette.DrawerBackground), "surfaceContainerLow" },
        { nameof(Palette.DrawerText), "onSurfaceVariant" },
        { nameof(Palette.DrawerIcon), "onSurfaceVariant" },
        { nameof(Palette.TextPrimary), "onSurface" },
        { nameof(Palette.TextSecondary), "onSurfaceVariant" },
        { nameof(Palette.ActionDefault), "onSurfaceVariant" },
        { nameof(Palette.Divider), "outlineVariant" },
        { nameof(Palette.DividerLight), "outlineVariant" },
        { nameof(Palette.LinesDefault), "outlineVariant" },
        { nameof(Palette.TableLines), "outlineVariant" },
        { nameof(Palette.LinesInputs), "outline" },
        { nameof(Palette.TableStriped), "surfaceContainerLow" },
        { nameof(Palette.Skeleton), "surfaceContainerHighest" },
    };

    [Theory]
    [MemberData(nameof(PaletteRows))]
    public void Palette_ColourRoles_ComeFromTheTokens(string property, string token)
    {
        PaletteValue(property).ShouldBe(new MudColor(Color(token)));
    }

    public static TheoryData<string, string, string> AlphaRows => new()
    {
        { nameof(Palette.TextDisabled), "onSurface", "disabledContentOpacity" },
        { nameof(Palette.ActionDisabled), "onSurface", "disabledContentOpacity" },
        { nameof(Palette.ActionDisabledBackground), "onSurface", "disabledContainerOpacity" },
        { nameof(Palette.TableHover), "onSurface", "hoverOpacity" },
        { nameof(Palette.OverlayDark), "scrim", "scrimOpacity" },
    };

    [Theory]
    [MemberData(nameof(AlphaRows))]
    public void Palette_AlphaDerivedValues_UseTheStateOpacities(string property, string color, string opacity)
    {
        PaletteValue(property).ShouldBe(new MudColor(Rgba(color, opacity)));
    }

    [Fact]
    public void Palette_AlphaValues_MatchTheGuide()
    {
        Theme.PaletteLight.TextDisabled.ShouldBe(new MudColor("rgba(31,27,19,0.38)"));
        Theme.PaletteLight.ActionDisabledBackground.ShouldBe(new MudColor("rgba(31,27,19,0.12)"));
        Theme.PaletteLight.TableHover.ShouldBe(new MudColor("rgba(31,27,19,0.08)"));
        Theme.PaletteLight.OverlayDark.ShouldBe("rgba(0,0,0,0.32)");
        AdminTheme.WithOpacity(Zebda.Ui.ZebdaTokens.Colors.OnSurface, 0.38).ShouldBe("rgba(31,27,19,0.38)");
    }

    [Fact]
    public void Palette_StateOpacities_ComeFromTheTokens()
    {
        Theme.PaletteLight.HoverOpacity.ShouldBe(State.GetProperty("hoverOpacity").GetDouble());
        Theme.PaletteLight.RippleOpacity.ShouldBe(State.GetProperty("pressedOpacity").GetDouble());
    }

    public static TheoryData<string, string> TypographyRows => new()
    {
        { nameof(Typography.Default), "bodyMedium" },
        { nameof(Typography.H1), "displayLarge" },
        { nameof(Typography.H2), "displayMedium" },
        { nameof(Typography.H3), "displaySmall" },
        { nameof(Typography.H4), "headlineMedium" },
        { nameof(Typography.H5), "headlineSmall" },
        { nameof(Typography.H6), "titleLarge" },
        { nameof(Typography.Subtitle1), "titleMedium" },
        { nameof(Typography.Subtitle2), "titleSmall" },
        { nameof(Typography.Body1), "bodyLarge" },
        { nameof(Typography.Body2), "bodyMedium" },
        { nameof(Typography.Button), "labelLarge" },
        { nameof(Typography.Caption), "bodySmall" },
        { nameof(Typography.Overline), "labelSmall" },
    };

    [Theory]
    [MemberData(nameof(TypographyRows))]
    public void Typography_FollowsTheM3Scale_WithCairoAndNoLetterSpacing(string entry, string style)
    {
        var typography = (BaseTypography)typeof(Typography).GetProperty(entry)!.GetValue(Theme.Typography)!;
        var token = DesignTokens.Section("typography").GetProperty(style);

        typography.FontFamily.ShouldBe(DesignTokens.FontFamilyList());
        typography.FontSize.ShouldBe(DesignTokens.Rem(token.GetProperty("size")));
        typography.FontWeight.ShouldBe(DesignTokens.Number(token.GetProperty("weight")));
        typography.LineHeight.ShouldBe(DesignTokens.Number(token.GetProperty("height")));
        typography.LetterSpacing.ShouldBe("0px");
    }

    [Fact]
    public void Typography_ButtonAndOverline_AreNotUppercased()
    {
        Theme.Typography.Button.TextTransform.ShouldBe("none");
        Theme.Typography.Overline.TextTransform.ShouldBe("none");
    }

    [Fact]
    public void LayoutProperties_ComeFromTheTokens()
    {
        Theme.LayoutProperties.DefaultBorderRadius.ShouldBe("4px");
        Theme.LayoutProperties.AppbarHeight.ShouldBe("64px");
        Theme.LayoutProperties.DrawerWidthLeft.ShouldBe("240px");
        Theme.LayoutProperties.DrawerWidthRight.ShouldBe("240px");
        Theme.LayoutProperties.DefaultBorderRadius.ShouldBe(DesignTokens.Px(DesignTokens.Section("radius").GetProperty("xs")));
        Theme.LayoutProperties.AppbarHeight.ShouldBe(DesignTokens.Px(DesignTokens.Section("size").GetProperty("appBarHeight")));
        Theme.LayoutProperties.DrawerWidthLeft.ShouldBe(DesignTokens.Px(DesignTokens.Section("size").GetProperty("drawerWidth")));
    }

    [Fact]
    public void Shadows_AreNone_ThenTheFiveLevels_ThenLevel5()
    {
        var shadow = DesignTokens.Section("shadow");
        var elevation = Theme.Shadows.Elevation;

        elevation.Length.ShouldBe(new Shadow().Elevation.Length);
        elevation.Length.ShouldBe(26);
        elevation[0].ShouldBe("none");
        for (var level = 1; level <= 5; level++)
        {
            elevation[level].ShouldBe(shadow.GetProperty($"level{level}").GetString());
        }

        elevation.Skip(6).ShouldAllBe(e => e == shadow.GetProperty("level5").GetString());
    }

    [Fact]
    public void FontFamily_IsTheTokenStack() => AdminTheme.FontFamily.ShouldBe(DesignTokens.FontFamilyList());

    private static MudColor PaletteValue(string property) =>
        typeof(PaletteLight).GetProperty(property)!.GetValue(Theme.PaletteLight) switch
        {
            MudColor color => color,
            string text => new MudColor(text),
            var other => throw new ShouldAssertException($"{property} has unexpected type {other?.GetType().Name}"),
        };
}
