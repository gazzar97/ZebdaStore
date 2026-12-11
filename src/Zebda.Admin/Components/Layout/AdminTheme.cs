using System.Globalization;
using MudBlazor;
using Zebda.Ui;

namespace Zebda.Admin.Components.Layout;

/// <summary>
/// Admin MudBlazor theme built only from the Zebda design tokens (docs/13 §11.2). Cairo is self-hosted by
/// <c>Zebda.Ui</c>; no external font downloads. <c>AdminThemeTests</c> checks every mapping row.
/// </summary>
public static class AdminTheme
{
    private const int ShadowCount = 26;

    /// <summary>Cairo + fallbacks (<c>font.family</c> + <c>font.fallback</c>).</summary>
    public static readonly string[] FontFamily = ZebdaTokens.Font.Family;

    public static MudTheme Theme { get; } = new()
    {
        PaletteLight = BuildPalette(),
        Typography = BuildTypography(),
        LayoutProperties = new LayoutProperties
        {
            DefaultBorderRadius = ZebdaTokens.Radius.Xs,
            AppbarHeight = ZebdaTokens.Sizes.AppBarHeight,
            DrawerWidthLeft = ZebdaTokens.Sizes.DrawerWidth,
            DrawerWidthRight = ZebdaTokens.Sizes.DrawerWidth,
        },
        Shadows = new Shadow { Elevation = BuildElevation() },
    };

    private static PaletteLight BuildPalette() =>
        new()
        {
            Primary = ZebdaTokens.Colors.Primary,
            PrimaryContrastText = ZebdaTokens.Colors.OnPrimary,
            Secondary = ZebdaTokens.Colors.Secondary,
            SecondaryContrastText = ZebdaTokens.Colors.OnSecondary,
            Tertiary = ZebdaTokens.Colors.Tertiary,
            TertiaryContrastText = ZebdaTokens.Colors.OnTertiary,
            Info = ZebdaTokens.Colors.Info,
            InfoContrastText = ZebdaTokens.Colors.OnInfo,
            Success = ZebdaTokens.Colors.Success,
            SuccessContrastText = ZebdaTokens.Colors.OnSuccess,
            Warning = ZebdaTokens.Colors.Warning,
            WarningContrastText = ZebdaTokens.Colors.OnWarning,
            Error = ZebdaTokens.Colors.Error,
            ErrorContrastText = ZebdaTokens.Colors.OnError,
            Dark = ZebdaTokens.Colors.InverseSurface,
            DarkContrastText = ZebdaTokens.Colors.OnInverseSurface,
            Black = ZebdaTokens.Colors.OnSurface,
            White = ZebdaTokens.Colors.SurfaceContainerLowest,
            Background = ZebdaTokens.Colors.Surface,
            BackgroundGray = ZebdaTokens.Colors.SurfaceContainer,
            Surface = ZebdaTokens.Colors.SurfaceContainerLow,
            AppbarBackground = ZebdaTokens.Colors.Surface,
            AppbarText = ZebdaTokens.Colors.OnSurface,
            DrawerBackground = ZebdaTokens.Colors.SurfaceContainerLow,
            DrawerText = ZebdaTokens.Colors.OnSurfaceVariant,
            DrawerIcon = ZebdaTokens.Colors.OnSurfaceVariant,
            TextPrimary = ZebdaTokens.Colors.OnSurface,
            TextSecondary = ZebdaTokens.Colors.OnSurfaceVariant,
            TextDisabled = WithOpacity(ZebdaTokens.Colors.OnSurface, ZebdaTokens.State.DisabledContentOpacity),
            ActionDisabled = WithOpacity(ZebdaTokens.Colors.OnSurface, ZebdaTokens.State.DisabledContentOpacity),
            ActionDisabledBackground = WithOpacity(ZebdaTokens.Colors.OnSurface, ZebdaTokens.State.DisabledContainerOpacity),
            ActionDefault = ZebdaTokens.Colors.OnSurfaceVariant,
            Divider = ZebdaTokens.Colors.OutlineVariant,
            DividerLight = ZebdaTokens.Colors.OutlineVariant,
            LinesDefault = ZebdaTokens.Colors.OutlineVariant,
            TableLines = ZebdaTokens.Colors.OutlineVariant,
            LinesInputs = ZebdaTokens.Colors.Outline,
            TableHover = WithOpacity(ZebdaTokens.Colors.OnSurface, ZebdaTokens.State.HoverOpacity),
            TableStriped = ZebdaTokens.Colors.SurfaceContainerLow,
            Skeleton = ZebdaTokens.Colors.SurfaceContainerHighest,
            OverlayDark = WithOpacity(ZebdaTokens.Colors.Scrim, ZebdaTokens.State.ScrimOpacity),
            HoverOpacity = ZebdaTokens.State.HoverOpacity,
            RippleOpacity = ZebdaTokens.State.PressedOpacity,
        };

    private static Typography BuildTypography() => new()
    {
        Default = Apply(new DefaultTypography(), ZebdaTokens.Typography.BodyMedium),
        H1 = Apply(new H1Typography(), ZebdaTokens.Typography.DisplayLarge),
        H2 = Apply(new H2Typography(), ZebdaTokens.Typography.DisplayMedium),
        H3 = Apply(new H3Typography(), ZebdaTokens.Typography.DisplaySmall),
        H4 = Apply(new H4Typography(), ZebdaTokens.Typography.HeadlineMedium),
        H5 = Apply(new H5Typography(), ZebdaTokens.Typography.HeadlineSmall),
        H6 = Apply(new H6Typography(), ZebdaTokens.Typography.TitleLarge),
        Subtitle1 = Apply(new Subtitle1Typography(), ZebdaTokens.Typography.TitleMedium),
        Subtitle2 = Apply(new Subtitle2Typography(), ZebdaTokens.Typography.TitleSmall),
        Body1 = Apply(new Body1Typography(), ZebdaTokens.Typography.BodyLarge),
        Body2 = Apply(new Body2Typography(), ZebdaTokens.Typography.BodyMedium),
        Button = Apply(new ButtonTypography { TextTransform = "none" }, ZebdaTokens.Typography.LabelLarge),
        Caption = Apply(new CaptionTypography(), ZebdaTokens.Typography.BodySmall),
        Overline = Apply(new OverlineTypography { TextTransform = "none" }, ZebdaTokens.Typography.LabelSmall),
    };

    private static T Apply<T>(T typography, TypeStyle style)
        where T : BaseTypography
    {
        typography.FontFamily = ZebdaTokens.Font.Family;
        typography.FontSize = style.Size;
        typography.FontWeight = style.Weight;
        typography.LineHeight = style.LineHeight;
        typography.LetterSpacing = style.LetterSpacing;
        return typography;
    }

    /// <summary>Index 0 = no shadow, 1–5 = M3 levels 1–5, every higher index = level 5 (docs/13 §5.4).</summary>
    private static string[] BuildElevation()
    {
        string[] levels = [ZebdaTokens.Shadows.Level0, ZebdaTokens.Shadows.Level1, ZebdaTokens.Shadows.Level2, ZebdaTokens.Shadows.Level3, ZebdaTokens.Shadows.Level4, ZebdaTokens.Shadows.Level5];
        return Enumerable.Range(0, ShadowCount).Select(i => levels[Math.Min(i, levels.Length - 1)]).ToArray();
    }

    /// <summary>A colour token at an opacity token, as <c>rgba(r,g,b,a)</c> (e.g. <c>rgba(31,27,19,0.38)</c>).</summary>
    internal static string WithOpacity(string hex, double opacity)
    {
        var rgb = Convert.FromHexString(hex.AsSpan(1));
        return string.Create(CultureInfo.InvariantCulture, $"rgba({rgb[0]},{rgb[1]},{rgb[2]},{opacity})");
    }
}
