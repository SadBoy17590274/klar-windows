using System.Windows;
using System.Windows.Media;

namespace KlarPrototype;

public static class ThemeManager
{
    public static event Action? ThemeChanged;

    private static readonly Dictionary<string, string> OledDarkPalette = new()
    {
        ["AccentBrush"] = "#FFFFFF",
        ["OnAccentBrush"] = "#000000",
        ["WindowBgBrush"] = "#000000",
        ["SidebarBgBrush"] = "#000000",
        ["CardBgBrush"] = "#2B2B2B",
        ["CardHoverBgBrush"] = "#333333",
        ["SelectedBgBrush"] = "#333333",
        ["HoverBgBrush"] = "#333333",
        ["SurfaceBrush"] = "#333333",
        ["InputBgBrush"] = "#333333",
        ["BorderBrush"] = "#14FFFFFF",
        ["BorderStrongBrush"] = "#14FFFFFF",
        ["TextPrimaryBrush"] = "#FFFFFF",
        ["TextSecondaryBrush"] = "#C5C5C5",
        ["TextTertiaryBrush"] = "#C5C5C5",
        ["ChipBgBrush"] = "#333333",
        ["OutsideDayBgBrush"] = "#000000",
        ["ToastBgBrush"] = "#2B2B2B"
    };

    public static void Apply()
    {
        var resources = Application.Current.Resources;

        foreach (var pair in OledDarkPalette)
        {
            resources[pair.Key] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(pair.Value));
        }

        ThemeChanged?.Invoke();
    }
}
