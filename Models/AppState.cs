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
/// Einstellungen und Sitzungszustand der App. Die dauerhaften Werte werden
/// von <see cref="KlarPrototype.Services.LocalStore"/> gespeichert und geladen.
/// </summary>
public static class AppState
{
    public static bool OnboardingCompleted { get; set; }
    public static bool IsDark { get; set; } = true;
    public static bool AnimationsEnabled { get; set; } = true;
    public static bool HintsEnabled { get; set; } = true;
    public static DayOfWeek WeekStart { get; set; } = DayOfWeek.Monday;
    public static DemoView CurrentView { get; set; } = DemoView.Notes;
    public static SettingsCategory SettingsCategory { get; set; } = SettingsCategory.Appearance;
    public static string WorkspaceName { get; set; } = "Mein Klar";
    public static bool StartOnNotes { get; set; } = true;
    public static bool CalendarReminders { get; set; } = true;
    public static bool CalendarHolidays { get; set; } = true;
    public static bool WindowPlacementSaved { get; set; }
    public static bool WindowMaximized { get; set; } = true;
    public static double WindowLeft { get; set; }
    public static double WindowTop { get; set; }
    public static double WindowWidth { get; set; }
    public static double WindowHeight { get; set; }
}
