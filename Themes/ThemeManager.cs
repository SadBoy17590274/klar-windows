using System.Windows;
using System.Windows.Media;

namespace KlarPrototype;

public enum ThemeMode
{
    Dark,
    Light
}

public static class ThemeManager
{
    public static ThemeMode Current { get; private set; } = ThemeMode.Dark;
    public static event Action? ThemeChanged;

    private static readonly Dictionary<string, string> DarkPalette = new()
    {
        ["WindowBgBrush"] = "#060606",
        ["SidebarBgBrush"] = "#0D0D0D",
        ["CardBgBrush"] = "#121212",
        ["CardHoverBgBrush"] = "#171717",
        ["SelectedBgBrush"] = "#1A1A1A",
        ["HoverBgBrush"] = "#1D1D1D",
        ["SurfaceBrush"] = "#171717",
        ["InputBgBrush"] = "#1A1A1A",
        ["BorderBrush"] = "#242424",
        ["BorderStrongBrush"] = "#363636",
        ["TextPrimaryBrush"] = "#F6F4EF",
        ["TextSecondaryBrush"] = "#A5A29B",
        ["TextTertiaryBrush"] = "#716E67",
        ["ChipBgBrush"] = "#1B1B1B",
        ["OutsideDayBgBrush"] = "#0B0B0B",
        ["ToastBgBrush"] = "#202020"
    };

    private static readonly Dictionary<string, string> LightPalette = new()
    {
        ["WindowBgBrush"] = "#F3F0EA",
        ["SidebarBgBrush"] = "#FFFFFF",
        ["CardBgBrush"] = "#FFFFFF",
        ["CardHoverBgBrush"] = "#FCFAF7",
        ["SelectedBgBrush"] = "#F6F2EC",
        ["HoverBgBrush"] = "#F2EEE7",
        ["SurfaceBrush"] = "#F7F4EF",
        ["InputBgBrush"] = "#F4F1EB",
        ["BorderBrush"] = "#EAE4DB",
        ["BorderStrongBrush"] = "#D7D0C5",
        ["TextPrimaryBrush"] = "#1A1917",
        ["TextSecondaryBrush"] = "#706A61",
        ["TextTertiaryBrush"] = "#9B958A",
        ["ChipBgBrush"] = "#F5F1EB",
        ["OutsideDayBgBrush"] = "#FAF8F4",
        ["ToastBgBrush"] = "#24211D"
    };

    public static void Apply(ThemeMode mode)
    {
        Current = mode;
        var palette = mode == ThemeMode.Dark ? DarkPalette : LightPalette;
        var resources = Application.Current.Resources;

        foreach (var pair in palette)
        {
            resources[pair.Key] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(pair.Value));
        }

        ThemeChanged?.Invoke();
    }

    public static void Toggle()
    {
        Apply(Current == ThemeMode.Dark ? ThemeMode.Light : ThemeMode.Dark);
    }
}
