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
        ["AccentBrush"] = "#F5F5F5",
        ["OnAccentBrush"] = "#0A0A0A",
        ["WindowBgBrush"] = "#050505",
        ["SidebarBgBrush"] = "#0B0B0B",
        ["CardBgBrush"] = "#111111",
        ["CardHoverBgBrush"] = "#171717",
        ["SelectedBgBrush"] = "#232323",
        ["HoverBgBrush"] = "#1C1C1C",
        ["SurfaceBrush"] = "#171717",
        ["InputBgBrush"] = "#181818",
        ["BorderBrush"] = "#2A2A2A",
        ["BorderStrongBrush"] = "#444444",
        ["TextPrimaryBrush"] = "#F5F5F5",
        ["TextSecondaryBrush"] = "#A9A9A9",
        ["TextTertiaryBrush"] = "#777777",
        ["ChipBgBrush"] = "#1C1C1C",
        ["OutsideDayBgBrush"] = "#090909",
        ["ToastBgBrush"] = "#242424"
    };

    private static readonly Dictionary<string, string> LightPalette = new()
    {
        ["AccentBrush"] = "#171717",
        ["OnAccentBrush"] = "#FAFAFA",
        ["WindowBgBrush"] = "#F4F4F4",
        ["SidebarBgBrush"] = "#FFFFFF",
        ["CardBgBrush"] = "#FFFFFF",
        ["CardHoverBgBrush"] = "#FAFAFA",
        ["SelectedBgBrush"] = "#E9E9E9",
        ["HoverBgBrush"] = "#F1F1F1",
        ["SurfaceBrush"] = "#F5F5F5",
        ["InputBgBrush"] = "#F3F3F3",
        ["BorderBrush"] = "#E2E2E2",
        ["BorderStrongBrush"] = "#C9C9C9",
        ["TextPrimaryBrush"] = "#171717",
        ["TextSecondaryBrush"] = "#5F5F5F",
        ["TextTertiaryBrush"] = "#777777",
        ["ChipBgBrush"] = "#F0F0F0",
        ["OutsideDayBgBrush"] = "#F8F8F8",
        ["ToastBgBrush"] = "#202020"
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
