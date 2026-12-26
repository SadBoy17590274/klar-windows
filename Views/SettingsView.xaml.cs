using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using KlarPrototype.Controls;
using KlarPrototype.Models;
using KlarPrototype.Services;

namespace KlarPrototype.Views;

public partial class SettingsView : UserControl
{
    private bool _loading = true;
    private SettingsCategory _currentCategory = SettingsCategory.Appearance;

    public SettingsView()
    {
        InitializeComponent();
        UpdateVersionText.Text = $"Installierte Version {GitHubUpdater.FormatVersion(GitHubUpdater.GetCurrentVersion())}";
        SyncAllFromState();
        _loading = false;
        ShowCategory(AppState.SettingsCategory, false);
    }

    private MainWindow? Host => Window.GetWindow(this) as MainWindow;

    private FrameworkElement ActivePanel => _currentCategory switch
    {
        SettingsCategory.Appearance => AppearancePanel,
        SettingsCategory.General => GeneralPanel,
        SettingsCategory.Calendar => CalendarPanel,
        _ => DataPanel
    };

    /// <summary>Übernimmt Änderungen, die über globale Tastenkürzel ausgelöst wurden.</summary>
    public void SyncFromAppState() => SyncAllFromState();

    public void SetUpdateStatus(string text) => UpdateStatusText.Text = text;

    public void SetUpdateBusy(bool busy)
    {
        CheckUpdatesButton.IsEnabled = !busy;
        CheckUpdatesButton.Content = busy ? "Suche nach Updates …" : "Nach Updates suchen";
        if (busy) UpdateStatusText.Text = "Suche auf GitHub nach einer neuen Version …";
    }

    public void RefreshDataSummary()
    {
        NotesCountText.Text = LocalData.Notes.Count.ToString();
        TasksCountText.Text = LocalData.Tasks.Count.ToString();
        EventsCountText.Text = LocalData.Events.Count.ToString();
        ProjectsCountText.Text = LocalData.Projects.Count.ToString();
        FilesCountText.Text = LocalData.Files.Count.ToString();
        FoldersCountText.Text = LocalData.Folders.Count.ToString();
    }

    public void ShowCategory(SettingsCategory category, bool animate = true)
    {
        _currentCategory = category;
        AppState.SettingsCategory = category;
        LocalStore.Save();

        AppearancePanel.Visibility = category == SettingsCategory.Appearance ? Visibility.Visible : Visibility.Collapsed;
        GeneralPanel.Visibility = category == SettingsCategory.General ? Visibility.Visible : Visibility.Collapsed;
        CalendarPanel.Visibility = category == SettingsCategory.Calendar ? Visibility.Visible : Visibility.Collapsed;
        DataPanel.Visibility = category == SettingsCategory.Data ? Visibility.Visible : Visibility.Collapsed;

        switch (category)
        {
            case SettingsCategory.Appearance:
                Header.Title = "Darstellung";
                Header.Subtitle = "So fühlt sich Klar für dich an.";
                break;
            case SettingsCategory.General:
                Header.Title = "Allgemein";
                Header.Subtitle = "Die kleinen Grundeinstellungen für deinen Arbeitsraum.";
                break;
            case SettingsCategory.Calendar:
                Header.Title = "Kalender";
                Header.Subtitle = "Wie dein Kalender denkt und sich zeigt.";
                break;
            case SettingsCategory.Data:
                Header.Title = "Daten";
                Header.Subtitle = "Alles, was du hier anlegst, bleibt auf diesem Gerät.";
                break;
        }

        RefreshDataSummary();
        UpdateSettingsTabStyles();

        if (animate)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() => Host?.PlayReveal(ActivePanel)));
        }
    }

    private void UpdateSettingsTabStyles()
    {
        var accent = (Brush)FindResource("AccentBrush");
        ApplyTabStyle(AppearanceTabButton, AppearanceTabIcon, AppearanceTabLabel,
            _currentCategory == SettingsCategory.Appearance, accent);
        ApplyTabStyle(GeneralTabButton, GeneralTabIcon, GeneralTabLabel,
            _currentCategory == SettingsCategory.General, accent);
        ApplyTabStyle(CalendarTabButton, CalendarTabIcon, CalendarTabLabel,
            _currentCategory == SettingsCategory.Calendar, accent);
        ApplyTabStyle(DataTabButton, DataTabIcon, DataTabLabel,
            _currentCategory == SettingsCategory.Data, accent);
    }

    private static void ApplyTabStyle(Button button, IconView icon, TextBlock label, bool active, Brush accent)
    {
        if (active)
        {
            icon.Foreground = accent;
            label.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimaryBrush");
            label.FontWeight = FontWeights.SemiBold;
            button.SetResourceReference(Control.BackgroundProperty, "SelectedBgBrush");
        }
        else
        {
            icon.SetResourceReference(Control.ForegroundProperty, "TextSecondaryBrush");
            label.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondaryBrush");
            label.FontWeight = FontWeights.Medium;
            button.Background = Brushes.Transparent;
        }
    }

    private void SyncAllFromState()
    {
        _loading = true;
        DarkOption.IsChecked = ThemeManager.Current == ThemeMode.Dark;
        LightOption.IsChecked = ThemeManager.Current == ThemeMode.Light;
        AnimationSwitch.IsChecked = AppState.AnimationsEnabled;
        HintsSwitch.IsChecked = AppState.HintsEnabled;
        SyncWeekRadiosInternal();
        StartTodayOption.IsChecked = AppState.StartOnToday;
        StartCalendarOption.IsChecked = !AppState.StartOnToday;
        WorkspaceNameBox.Text = AppState.WorkspaceName;
        RemindersSwitch.IsChecked = AppState.CalendarReminders;
        HolidaysSwitch.IsChecked = AppState.CalendarHolidays;
        UpdateStateLabels();
        RefreshDataSummary();
        _loading = false;
    }

    private void SyncWeekRadiosInternal()
    {
        var monday = AppState.WeekStart == DayOfWeek.Monday;
        WeekMondayAppearance.IsChecked = monday;
        WeekSundayAppearance.IsChecked = !monday;
        WeekMondayCalendar.IsChecked = monday;
        WeekSundayCalendar.IsChecked = !monday;
    }

    private void SyncWeekRadios()
    {
        var wasLoading = _loading;
        _loading = true;
        SyncWeekRadiosInternal();
        _loading = wasLoading;
    }

    private void UpdateStateLabels()
    {
        AnimationStateText.Text = AppState.AnimationsEnabled ? "An" : "Aus";
        HintsStateText.Text = AppState.HintsEnabled ? "An" : "Aus";
        RemindersStateText.Text = AppState.CalendarReminders ? "An" : "Aus";
        HolidaysStateText.Text = AppState.CalendarHolidays ? "An" : "Aus";
    }

    private void DarkOption_Checked(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        AppState.IsDark = true;
        ThemeManager.Apply(ThemeMode.Dark);
        LocalStore.Save();
    }

    private void LightOption_Checked(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        AppState.IsDark = false;
        ThemeManager.Apply(ThemeMode.Light);
        LocalStore.Save();
    }

    private void AnimationSwitch_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        AppState.AnimationsEnabled = AnimationSwitch.IsChecked == true;
        UpdateStateLabels();
        LocalStore.Save();
    }

    private void HintsSwitch_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        AppState.HintsEnabled = HintsSwitch.IsChecked == true;
        UpdateStateLabels();
        LocalStore.Save();
    }

    private void WeekStart_Checked(object sender, RoutedEventArgs e)
    {
        if (_loading || sender is not FrameworkElement { Tag: string tag }) return;
        var next = tag == "Sunday" ? DayOfWeek.Sunday : DayOfWeek.Monday;
        if (AppState.WeekStart == next) return;
        AppState.WeekStart = next;
        SyncWeekRadios();
        LocalStore.Save();
    }

    private void StartView_Checked(object sender, RoutedEventArgs e)
    {
        if (_loading || sender is not FrameworkElement { Tag: string tag }) return;
        var today = tag == "Today";
        if (AppState.StartOnToday == today) return;
        AppState.StartOnToday = today;
        _loading = true;
        StartTodayOption.IsChecked = today;
        StartCalendarOption.IsChecked = !today;
        _loading = false;
        LocalStore.Save();
    }

    private void WorkspaceNameBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_loading) return;
        AppState.WorkspaceName = WorkspaceNameBox.Text;
        LocalStore.Save();
        Host?.RefreshWorkspaceBrand();
    }

    private void RemindersSwitch_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        AppState.CalendarReminders = RemindersSwitch.IsChecked == true;
        UpdateStateLabels();
        LocalStore.Save();
    }

    private void HolidaysSwitch_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        AppState.CalendarHolidays = HolidaysSwitch.IsChecked == true;
        UpdateStateLabels();
        LocalStore.Save();
    }

    private void Reset_Click(object sender, RoutedEventArgs e) => Host?.OpenResetDialog();
    private void CheckUpdates_Click(object sender, RoutedEventArgs e) => Host?.CheckForUpdatesManually();

    private void SettingsTab_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: string tag } ||
            !Enum.TryParse<SettingsCategory>(tag, out var category) ||
            category == _currentCategory)
            return;
        ShowCategory(category, true);
    }

    private void SettingsBack_Click(object sender, RoutedEventArgs e) => Host?.LeaveSettings();
}
