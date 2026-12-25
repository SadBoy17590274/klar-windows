namespace KlarPrototype.Models;

public enum DemoView
{
    Today,
    Calendar,
    Notes,
    Tasks,
    Projects,
    Files,
    Settings
}

public enum SettingsCategory
{
    Appearance,
    General,
    Calendar,
    Data
}

/// <summary>
/// Flüchtiger Prototyp-Zustand. Wird bewusst noch nicht gespeichert.
/// </summary>
public static class AppState
{
    public static bool IsDark { get; set; } = true;
    public static bool AnimationsEnabled { get; set; } = true;
    public static bool HintsEnabled { get; set; } = true;
    public static DayOfWeek WeekStart { get; set; } = DayOfWeek.Monday;
    public static DemoView CurrentView { get; set; } = DemoView.Today;
    public static string CurrentFolder { get; set; } = "Persönlich";
    public static SettingsCategory SettingsCategory { get; set; } = SettingsCategory.Appearance;
    public static string WorkspaceName { get; set; } = "Mein Klar";
    public static bool StartOnToday { get; set; } = true;
    public static bool CalendarReminders { get; set; } = true;
    public static bool CalendarHolidays { get; set; } = true;
}
