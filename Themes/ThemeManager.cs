using System.Windows;
using System.Windows.Media;

namespace KlarPrototype;

public static class ThemeManager
{
    public static event Action? ThemeChanged;

    private static readonly Dictionary<string, string> OledDarkPalette = new()
    {
        ["AccentBrush"] = "#F1F5F9",
        ["OnAccentBrush"] = "#0B1220",
        ["CardBgBrush"] = "#182235",
        ["CardHoverBgBrush"] = "#22304A",
        ["SelectedBgBrush"] = "#22304A",
        ["HoverBgBrush"] = "#22304A",
        ["SurfaceBrush"] = "#22304A",
        ["InputBgBrush"] = "#22304A",
        ["BorderBrush"] = "#17FFFFFF",
        ["BorderStrongBrush"] = "#17FFFFFF",
        ["TextPrimaryBrush"] = "#F1F5F9",
        ["TextSecondaryBrush"] = "#94A3B8",
        ["TextTertiaryBrush"] = "#94A3B8",
        ["ChipBgBrush"] = "#22304A",
        ["OutsideDayBgBrush"] = "#111C33",
        ["ToastBgBrush"] = "#182235"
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
