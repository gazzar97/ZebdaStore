using MudBlazor;

namespace Zebda.Admin.Components.Layout;

/// <summary>Admin theme. Arabic font stack without external font downloads.</summary>
public static class AdminTheme
{
    public static readonly string[] FontFamily = ["Cairo", "Noto Kufi Arabic", "Tahoma", "sans-serif"];

    public static MudTheme Theme { get; } = new()
    {
        Typography = new Typography
        {
            Default = new DefaultTypography { FontFamily = FontFamily },
        },
    };
}
