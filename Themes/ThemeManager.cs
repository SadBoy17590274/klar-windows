using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;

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
        ["ToastBgBrush"] = "#182235",
        ["ButtonBackgroundBrush"] = "#E5EAF0",
        ["ButtonForegroundBrush"] = "#0B1220",
        ["ButtonHoverBrush"] = "#FFFFFF",
        ["ButtonPressedBrush"] = "#CCCCCC",
        ["ButtonBorderBrush"] = "#E5EAF0"
    };

    private static readonly Dictionary<string, string> LightPalette = new()
    {
        ["AccentBrush"] = "#0F172A",
        ["OnAccentBrush"] = "#FFFFFF",
        ["CardBgBrush"] = "#F3F6FA",
        ["CardHoverBgBrush"] = "#E6ECF2",
        ["SelectedBgBrush"] = "#E6ECF2",
        ["HoverBgBrush"] = "#E6ECF2",
        ["SurfaceBrush"] = "#E6ECF2",
        ["InputBgBrush"] = "#E6ECF2",
        ["BorderBrush"] = "#D9FFFFFF",
        ["BorderStrongBrush"] = "#D9FFFFFF",
        ["TextPrimaryBrush"] = "#0F172A",
        ["TextSecondaryBrush"] = "#475569",
        ["TextTertiaryBrush"] = "#475569",
        ["ChipBgBrush"] = "#E6ECF2",
        ["OutsideDayBgBrush"] = "#EAF4FF",
        ["ToastBgBrush"] = "#F3F6FA",
        ["ButtonBackgroundBrush"] = "#FFFFFF",
        ["ButtonForegroundBrush"] = "#0F172A",
        ["ButtonHoverBrush"] = "#F8FAFC",
        ["ButtonPressedBrush"] = "#E6ECF2",
        ["ButtonBorderBrush"] = "#FFFFFF"
    };

    public static void Apply(ThemeMode mode)
    {
        Current = mode;
        var resources = Application.Current.Resources;
        var palette = mode == ThemeMode.Dark ? DarkPalette : LightPalette;

        foreach (var pair in palette)
        {
            resources[pair.Key] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(pair.Value));
        }

        var dark = mode == ThemeMode.Dark;
        resources["WindowBgBrush"] = CreateBackgroundBrush(dark);
        resources["CardShadowEffect"] = CreateShadow(
            dark ? "#000000" : "#0F172A", dark ? 20 : 12, dark ? 8 : 4, dark ? 0.35 : 0.10);
        resources["ButtonShadowEffect"] = CreateShadow(
            dark ? "#000000" : "#0F172A", dark ? 16 : 6, dark ? 4 : 2, dark ? 0.28 : 0.08);
        resources["ToolTipShadowEffect"] = CreateShadow(
            dark ? "#000000" : "#0F172A", dark ? 20 : 16, dark ? 6 : 4, dark ? 0.40 : 0.12);
        resources["DialogShadowEffect"] = CreateShadow(
            dark ? "#000000" : "#0F172A", dark ? 50 : 32, dark ? 18 : 12, dark ? 0.48 : 0.16);

        ThemeChanged?.Invoke();
    }

    public static void Toggle()
    {
        Apply(Current == ThemeMode.Dark ? ThemeMode.Light : ThemeMode.Dark);
    }

    private static LinearGradientBrush CreateBackgroundBrush(bool dark)
    {
        var top = dark ? "#0B1220" : "#DCEEFF";
        var bottom = dark ? "#111C33" : "#EAF4FF";
        var brush = new LinearGradientBrush
        {
            StartPoint = new Point(0.5, 0),
            EndPoint = new Point(0.5, 1),
            GradientStops =
            {
                new GradientStop((Color)ColorConverter.ConvertFromString(top), 0),
                new GradientStop((Color)ColorConverter.ConvertFromString(bottom), 1)
            }
        };
        brush.Freeze();
        return brush;
    }

    private static DropShadowEffect CreateShadow(string color, double blurRadius, double shadowDepth, double opacity)
    {
        var effect = new DropShadowEffect
        {
            Color = (Color)ColorConverter.ConvertFromString(color),
            BlurRadius = blurRadius,
            ShadowDepth = shadowDepth,
            Direction = 270,
            Opacity = opacity,
            RenderingBias = RenderingBias.Performance
        };
        effect.Freeze();
        return effect;
    }
}
