namespace Zebda.Ui;

/// <summary>
/// Zebda design tokens for C# (MudBlazor theme). Hand-written mirror of <c>design/tokens.json</c>; values are CSS strings.
/// Names and conversions: docs/13-design-system.md §11.1. <c>DesignTokensTests</c> fails when this class drifts from the JSON.
/// Do not change a value here without changing <c>design/tokens.json</c> first.
/// </summary>
public static class ZebdaTokens
{
    /// <summary>Material 3 colour roles (seed <c>#F2B705</c>) and the derived semantic colours (docs/13 §3).</summary>
    public static class Colors
    {
        public const string Brand = "#F2B705";
        public const string Primary = "#775A0B";
        public const string OnPrimary = "#FFFFFF";
        public const string PrimaryContainer = "#FFDF9D";
        public const string OnPrimaryContainer = "#5B4300";
        public const string PrimaryFixed = "#FFDF9D";
        public const string PrimaryFixedDim = "#E9C16C";
        public const string OnPrimaryFixed = "#251A00";
        public const string OnPrimaryFixedVariant = "#5B4300";
        public const string Secondary = "#6B5D3F";
        public const string OnSecondary = "#FFFFFF";
        public const string SecondaryContainer = "#F5E0BB";
        public const string OnSecondaryContainer = "#52452A";
        public const string Tertiary = "#4A6547";
        public const string OnTertiary = "#FFFFFF";
        public const string TertiaryContainer = "#CCEBC4";
        public const string OnTertiaryContainer = "#334D31";
        public const string Error = "#BA1A1A";
        public const string OnError = "#FFFFFF";
        public const string ErrorContainer = "#FFDAD6";
        public const string OnErrorContainer = "#93000A";
        public const string Surface = "#FFF8F2";
        public const string OnSurface = "#1F1B13";
        public const string OnSurfaceVariant = "#4D4639";
        public const string SurfaceDim = "#E2D9CC";
        public const string SurfaceBright = "#FFF8F2";
        public const string SurfaceContainerLowest = "#FFFFFF";
        public const string SurfaceContainerLow = "#FCF2E5";
        public const string SurfaceContainer = "#F6ECDF";
        public const string SurfaceContainerHigh = "#F1E7D9";
        public const string SurfaceContainerHighest = "#EBE1D4";
        public const string Outline = "#7F7667";
        public const string OutlineVariant = "#D0C5B4";
        public const string Shadow = "#000000";
        public const string Scrim = "#000000";
        public const string InverseSurface = "#353027";
        public const string OnInverseSurface = "#F9EFE2";
        public const string InversePrimary = "#E9C16C";
        public const string SurfaceTint = "#775A0B";
        public const string Success = "#4C662B";
        public const string OnSuccess = "#FFFFFF";
        public const string SuccessContainer = "#CEEDA3";
        public const string OnSuccessContainer = "#364E15";
        public const string Warning = "#7F5610";
        public const string OnWarning = "#FFFFFF";
        public const string WarningContainer = "#FFDDB2";
        public const string OnWarningContainer = "#624000";
        public const string Info = "#236488";
        public const string OnInfo = "#FFFFFF";
        public const string InfoContainer = "#C7E7FF";
        public const string OnInfoContainer = "#004C6D";
    }

    /// <summary>Font stacks (docs/13 §4): Cairo (self-hosted) + fallbacks; mono only for codes and temporary passwords.</summary>
    public static class Font
    {
        public static readonly string[] Family = ["Cairo", "Noto Kufi Arabic", "Tahoma", "sans-serif"];

        public static readonly string[] Mono = ["ui-monospace", "Consolas", "monospace"];
    }

    /// <summary>Material 3 type scale (docs/13 §4): size in rem, weight, line-height ratio, letter spacing 0 (D-036).</summary>
    public static class Typography
    {
        public static readonly TypeStyle DisplayLarge = new("3.5625rem", "400", "1.12", "0px");
        public static readonly TypeStyle DisplayMedium = new("2.8125rem", "400", "1.16", "0px");
        public static readonly TypeStyle DisplaySmall = new("2.25rem", "400", "1.22", "0px");
        public static readonly TypeStyle HeadlineLarge = new("2rem", "400", "1.25", "0px");
        public static readonly TypeStyle HeadlineMedium = new("1.75rem", "400", "1.29", "0px");
        public static readonly TypeStyle HeadlineSmall = new("1.5rem", "400", "1.33", "0px");
        public static readonly TypeStyle TitleLarge = new("1.375rem", "400", "1.27", "0px");
        public static readonly TypeStyle TitleMedium = new("1rem", "500", "1.5", "0px");
        public static readonly TypeStyle TitleSmall = new("0.875rem", "500", "1.43", "0px");
        public static readonly TypeStyle BodyLarge = new("1rem", "400", "1.5", "0px");
        public static readonly TypeStyle BodyMedium = new("0.875rem", "400", "1.43", "0px");
        public static readonly TypeStyle BodySmall = new("0.75rem", "400", "1.33", "0px");
        public static readonly TypeStyle LabelLarge = new("0.875rem", "500", "1.43", "0px");
        public static readonly TypeStyle LabelMedium = new("0.75rem", "500", "1.33", "0px");
        public static readonly TypeStyle LabelSmall = new("0.6875rem", "500", "1.45", "0px");
    }

    /// <summary>Corner radii (docs/13 §5.3).</summary>
    public static class Radius
    {
        public const string None = "0px";
        public const string Xs = "4px";
        public const string Sm = "8px";
        public const string Md = "12px";
        public const string Lg = "16px";
        public const string Xl = "28px";
        public const string Full = "9999px";
    }

    /// <summary>Material 3 key + ambient shadows per elevation level (docs/13 §5.4).</summary>
    public static class Shadows
    {
        public const string Level0 = "none";
        public const string Level1 = "0 1px 2px 0 rgba(0, 0, 0, 0.3), 0 1px 3px 1px rgba(0, 0, 0, 0.15)";
        public const string Level2 = "0 1px 2px 0 rgba(0, 0, 0, 0.3), 0 2px 6px 2px rgba(0, 0, 0, 0.15)";
        public const string Level3 = "0 1px 3px 0 rgba(0, 0, 0, 0.3), 0 4px 8px 3px rgba(0, 0, 0, 0.15)";
        public const string Level4 = "0 2px 3px 0 rgba(0, 0, 0, 0.3), 0 6px 10px 4px rgba(0, 0, 0, 0.15)";
        public const string Level5 = "0 4px 4px 0 rgba(0, 0, 0, 0.3), 0 8px 12px 6px rgba(0, 0, 0, 0.15)";
    }

    /// <summary>Material 3 state-layer and disabled opacities, 0–1 (docs/13 §3.4).</summary>
    public static class State
    {
        public const double HoverOpacity = 0.08;
        public const double FocusOpacity = 0.1;
        public const double PressedOpacity = 0.1;
        public const double DraggedOpacity = 0.16;
        public const double DisabledContentOpacity = 0.38;
        public const double DisabledContainerOpacity = 0.12;
        public const double ScrimOpacity = 0.32;
    }

    /// <summary>Component and layout sizes (docs/13 §5.2).</summary>
    public static class Sizes
    {
        public const string MinTouchTarget = "48px";
        public const string ButtonMinWidth = "120px";
        public const string ButtonMinWidthWide = "160px";
        public const string IconSmall = "20px";
        public const string Icon = "24px";
        public const string ListItemHeight = "56px";
        public const string AppBarHeight = "64px";
        public const string DrawerWidth = "240px";
        public const string ContentMaxWidth = "640px";
        public const string FormMaxWidth = "420px";
        public const string BorderWidth = "1px";
        public const string ProgressStrokeWidth = "2px";
        public const string LinearProgressHeight = "4px";
        public const string Thumbnail = "56px";
        public const string ImagePreview = "120px";
        public const string ProductCardWidth = "160px";
        public const string CategoryAvatar = "64px";
        public const string BrandLogo = "40px";
        public const string SplashLogo = "160px";
    }
}

/// <summary>One Material 3 text style as CSS strings: <c>font-size</c> (rem), <c>font-weight</c>, <c>line-height</c> (ratio), <c>letter-spacing</c>.</summary>
public sealed record TypeStyle(string Size, string Weight, string LineHeight, string LetterSpacing);
