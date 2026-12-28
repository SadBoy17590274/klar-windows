using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using KlarPrototype.Controls;
using KlarPrototype.Models;
using KlarPrototype.Services;
using KlarPrototype.Views;
using Microsoft.Win32;

namespace KlarPrototype;

public partial class MainWindow : Window
{
    private const double ExpandedSidebarWidth = 268;
    private const double CollapsedSidebarWidth = 76;
    private const double SidebarAutoCollapseWidth = 1280;
    private const double RegularSearchWidth = 460;
    private const double NarrowExpandedSearchWidth = 320;

    private static readonly DependencyProperty RevealGenerationProperty =
        DependencyProperty.RegisterAttached("RevealGeneration", typeof(int), typeof(MainWindow),
            new PropertyMetadata(0));

    private sealed class NavEntry
    {
        public required DemoView View { get; init; }
        public required Button Button { get; init; }
        public required IconView Icon { get; init; }
        public required TextBlock Label { get; init; }
        public FrameworkElement? CounterHost { get; init; }
    }

    private sealed class FolderEntry
    {
        public required string Folder { get; init; }
        public required Button Button { get; init; }
        public required IconView Icon { get; init; }
        public required TextBlock Label { get; init; }
    }

    private sealed class SettingsEntry
    {
        public required SettingsCategory Category { get; init; }
        public required Button Button { get; init; }
        public required IconView Icon { get; init; }
        public required TextBlock Label { get; init; }
    }

    private readonly List<NavEntry> _navEntries = new();
    private readonly List<FolderEntry> _folderEntries = new();
    private readonly List<SettingsEntry> _settingsEntries = new();
    private bool _windowLoaded;
    private bool _inSettings;
    private bool _suppressSearchChange;
    private bool _dialogOpen;
    private bool _dialogDismissable = true;
    private int _dialogVersion;
    private DemoView _returnView = DemoView.Today;
    private UserControl? _currentView;
    private SettingsView? _settingsView;
    private CancellationTokenSource? _toastCts;
    private readonly CancellationTokenSource _lifetimeCts = new();
    private bool _updateCheckInProgress;
    private bool _updateDownloadInProgress;
    private string _updateStatus = "Automatische Update-Prüfung beim Start aktiv.";
    private bool _startupUpdateCheckStarted;
    private bool _loadWarningShown;
    private string? _lastSaveErrorMessage;
    private bool _onboardingActive;
    private int _onboardingStep;
    private HwndSource? _hwndSource;
    private bool _sidebarCollapsed;
    private bool _responsiveSidebarCollapsed;

    public MainWindow()
    {
        InitializeComponent();
        FitWindowToWorkArea();

        _navEntries.AddRange(new[]
        {
            new NavEntry { View = DemoView.Today, Button = NavToday, Icon = NavTodayIcon, Label = NavTodayLabel, CounterHost = NavTodayCount.Parent as FrameworkElement },
            new NavEntry { View = DemoView.Calendar, Button = NavCalendar, Icon = NavCalendarIcon, Label = NavCalendarLabel },
            new NavEntry { View = DemoView.Notes, Button = NavNotes, Icon = NavNotesIcon, Label = NavNotesLabel, CounterHost = NavNotesCount.Parent as FrameworkElement },
            new NavEntry { View = DemoView.Tasks, Button = NavTasks, Icon = NavTasksIcon, Label = NavTasksLabel, CounterHost = NavTasksCount.Parent as FrameworkElement },
            new NavEntry { View = DemoView.Projects, Button = NavProjects, Icon = NavProjectsIcon, Label = NavProjectsLabel, CounterHost = NavProjectsCount.Parent as FrameworkElement },
            new NavEntry { View = DemoView.Files, Button = NavFiles, Icon = NavFilesIcon, Label = NavFilesLabel, CounterHost = NavFilesCount.Parent as FrameworkElement }
        });

        _settingsEntries.AddRange(new[]
        {
            new SettingsEntry { Category = SettingsCategory.Appearance, Button = SettingsAppearanceButton, Icon = SettingsAppearanceIcon, Label = SettingsAppearanceLabel },
            new SettingsEntry { Category = SettingsCategory.General, Button = SettingsGeneralButton, Icon = SettingsGeneralIcon, Label = SettingsGeneralLabel },
            new SettingsEntry { Category = SettingsCategory.Calendar, Button = SettingsCalendarButton, Icon = SettingsCalendarIcon, Label = SettingsCalendarLabel },
            new SettingsEntry { Category = SettingsCategory.Data, Button = SettingsDataButton, Icon = SettingsDataIcon, Label = SettingsDataLabel }
        });

        BuildFolderEntries();
        Loaded += MainWindow_Loaded;
        SizeChanged += MainWindow_SizeChanged;
        LocalData.Tasks.CollectionChanged += Tasks_CollectionChanged;
        AttachTaskHandlers();
        LocalStore.SaveFailed += LocalStore_SaveFailed;
        ThemeManager.ThemeChanged += ThemeManager_ThemeChanged;
    }

    // ==================================================================
    //  Maximieren: die Taskleiste darf nicht verdeckt werden
    // ==================================================================

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var handle = new WindowInteropHelper(this).Handle;
        _hwndSource = HwndSource.FromHwnd(handle);
        _hwndSource?.AddHook(WndProc);
    }

    protected override void OnClosed(EventArgs e)
    {
        LocalStore.Save();
        LocalStore.SaveFailed -= LocalStore_SaveFailed;
        ThemeManager.ThemeChanged -= ThemeManager_ThemeChanged;
        _lifetimeCts.Cancel();
        _lifetimeCts.Dispose();
        _hwndSource?.RemoveHook(WndProc);
        base.OnClosed(e);
    }

    private void ThemeManager_ThemeChanged()
    {
        if (!_windowLoaded) return;

        // Die aktiven Zustände halten ihre Pinsel als lokale Werte. Nach einem
        // Theme-Wechsel werden sie mit den neuen Akzentfarben neu angewendet.
        UpdateNavSelection(AppState.CurrentView, animateIndicator: false);
        if (AppState.CurrentView == DemoView.Calendar && _currentView is CalendarView calendar)
            calendar.RefreshData();
        if (SearchResultsCard.Visibility == Visibility.Visible && TopSearchBox.Text.Length > 0)
            PopulateSearchResults(TopSearchBox.Text);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        const int WmGetMinMaxInfo = 0x0024;
        if (msg == WmGetMinMaxInfo)
        {
            var monitor = MonitorFromWindow(hwnd, MonitorDefaultToNearest);
            var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            if (GetMonitorInfo(monitor, ref info))
            {
                var mmi = Marshal.PtrToStructure<MinMaxInfo>(lParam);
                var work = info.Work;
                var screen = info.Monitor;
                mmi.MaxPosition.X = work.Left - screen.Left;
                mmi.MaxPosition.Y = work.Top - screen.Top;
                mmi.MaxSize.X = work.Right - work.Left;
                mmi.MaxSize.Y = work.Bottom - work.Top;
                mmi.MaxTrackSize.X = Math.Max(mmi.MaxTrackSize.X, mmi.MaxSize.X);
                mmi.MaxTrackSize.Y = Math.Max(mmi.MaxTrackSize.Y, mmi.MaxSize.Y);
                Marshal.StructureToPtr(mmi, lParam, true);
                handled = true;
            }
        }
        return IntPtr.Zero;
    }

    private const uint MonitorDefaultToNearest = 2;

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MonitorInfo lpmi);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MinMaxInfo
    {
        public NativePoint Reserved;
        public NativePoint MaxSize;
        public NativePoint MaxPosition;
        public NativePoint MinTrackSize;
        public NativePoint MaxTrackSize;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct MonitorInfo
    {
        public int Size;
        public NativeRect Monitor;
        public NativeRect Work;
        public uint Flags;
    }

    private void FitWindowToWorkArea()
    {
        var workArea = SystemParameters.WorkArea;
        MinWidth = Math.Min(MinWidth, Math.Max(960, workArea.Width));
        MinHeight = Math.Min(MinHeight, Math.Max(620, workArea.Height));
        Width = Math.Min(1480, Math.Max(MinWidth, workArea.Width - 16));
        Height = Math.Min(920, Math.Max(MinHeight, workArea.Height - 16));
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = workArea.Left + (workArea.Width - Width) / 2;
        Top = workArea.Top + (workArea.Height - Height) / 2;
    }

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        if (_windowLoaded) return;
        _windowLoaded = true;
        _responsiveSidebarCollapsed = ActualWidth < SidebarAutoCollapseWidth;
        SetSidebarCollapsed(_responsiveSidebarCollapsed, animate: false);
        if (!AppState.OnboardingCompleted)
        {
            ShowOnboarding();
            return;
        }
        EnterMainWorkspace();
    }

    // ==================================================================
    //  Willkommensführung beim ersten Start
    // ==================================================================

    private sealed record OnboardingFeature(string IconKey, string Title, string Text);

    private sealed record OnboardingStep(
        string Eyebrow,
        string Title,
        string Summary,
        IReadOnlyList<OnboardingFeature> Features,
        string? CalloutTitle = null,
        string? CalloutText = null);

    private static readonly OnboardingStep[] OnboardingSteps =
    {
        new("WILLKOMMEN", "Schön, dass du da bist.",
            "Klar ist dein persönlicher Raum für Notizen, Termine, Aufgaben und Projekte. Ruhig, übersichtlich und ganz auf diesem Gerät.",
            new[]
            {
                new OnboardingFeature("IcoToday", "Heute", "Dein Tag auf einen Blick"),
                new OnboardingFeature("IcoCalendar", "Kalender", "Termine planen und sehen"),
                new OnboardingFeature("IcoNote", "Notizen & Aufgaben", "Gedanken und Schritte festhalten"),
                new OnboardingFeature("IcoProjects", "Projekte", "Ideen mit Richtung")
            }),
        new("SO GEHT'S", "In vier Klicks startklar.",
            "Du brauchst keine Einrichtung. Alles funktioniert direkt mit der Maus.",
            new[]
            {
                new OnboardingFeature("IcoPlus", "Neu anlegen", "Mit dem Plus oben rechts erstellst du Termine, Notizen, Aufgaben und Projekte."),
                new OnboardingFeature("IcoEdit", "Öffnen & bearbeiten", "Klicke auf eine Karte, um sie zu bearbeiten. Aufgaben hakst du direkt in der Liste ab."),
                new OnboardingFeature("IcoSearch", "Alles durchsuchen", "Über die Suchleiste oben in der Mitte findest du Termine, Notizen, Aufgaben, Projekte und Dateien."),
                new OnboardingFeature("IcoGear", "Einstellungen", "Unten in der Seitenleiste stellst du Darstellung, Kalender, Daten und Updates ein.")
            }),
        new("DEINE DATEN", "Bleibt bei dir. Dauerhaft.",
            "Klar speichert jede Änderung automatisch lokal auf deinem PC. Kein Konto, keine Cloud, kein Tracking.",
            new[]
            {
                new OnboardingFeature("IcoCheck", "Automatisch gespeichert", "Neue Einträge und Änderungen werden sofort auf der Festplatte abgelegt."),
                new OnboardingFeature("IcoDatabase", "Nach dem Neustart noch da", "Schließe Klar und öffne die App wieder – alle Daten sind weiterhin vorhanden."),
                new OnboardingFeature("IcoTrash", "Du behältst die Kontrolle", "Unter Einstellungen → Daten kannst du jederzeit alles zurücksetzen.")
            },
            "SPEICHERORT", @"%LOCALAPPDATA%\Klar\Daten"),
        new("FERTIG", "Dein Raum wartet.",
            "Du bist startklar. Lege deinen ersten Termin, deine erste Notiz oder deine erste Aufgabe an. Klar prüft beim Start außerdem automatisch auf Updates.",
            new[]
            {
                new OnboardingFeature("IcoSparkles", "Tipp", "Mit der Hauptaktion oben rechts beginnst du mit einem neuen Eintrag. Alle Bereiche findest du in der linken Seitenleiste.")
            })
    };

    private void ShowOnboarding()
    {
        _onboardingActive = true;
        _onboardingStep = 0;
        CloseSearch(true);
        Root.Visibility = Visibility.Collapsed;
        OnboardingLayer.Visibility = Visibility.Visible;
        OnboardingLayer.Opacity = 1;
        RenderOnboardingStep();
    }

    private void RenderOnboardingStep()
    {
        var step = OnboardingSteps[_onboardingStep];
        OnboardingStepLabel.Text = $"EINRICHTUNG · {_onboardingStep + 1} VON {OnboardingSteps.Length}";
        OnboardingBackButton.Visibility = _onboardingStep > 0 ? Visibility.Visible : Visibility.Collapsed;
        var nextLabel = _onboardingStep == OnboardingSteps.Length - 1 ? "Los geht's" : "Weiter";
        OnboardingNextButton.Content = nextLabel;
        AutomationProperties.SetName(OnboardingNextButton, nextLabel);

        OnboardingDots.Children.Clear();
        for (var i = 0; i < OnboardingSteps.Length; i++)
        {
            var dot = new Border
            {
                Width = i == _onboardingStep ? 24 : 8,
                Height = 8,
                CornerRadius = new CornerRadius(4),
                Margin = new Thickness(4, 0, 0, 0),
                Opacity = i == _onboardingStep ? 1 : i < _onboardingStep ? 0.55 : 0.22
            };
            dot.SetResourceReference(Border.BackgroundProperty, "AccentBrush");
            OnboardingDots.Children.Add(dot);
        }

        OnboardingContent.Children.Clear();
        OnboardingContent.Children.Add(new TextBlock
        {
            Text = step.Eyebrow,
            Style = (Style)FindResource("EyebrowTextStyle")
        });
        var title = new TextBlock
        {
            Text = step.Title,
            FontFamily = (FontFamily)FindResource("DisplayFont"),
            FontSize = 34,
            FontWeight = FontWeights.SemiBold,
            LineHeight = 40,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 9, 0, 0)
        };
        title.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimaryBrush");
        OnboardingContent.Children.Add(title);

        var summary = new TextBlock
        {
            Text = step.Summary,
            Style = (Style)FindResource("BodyTextStyle"),
            FontSize = 14,
            LineHeight = 21,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 12, 0, 0)
        };
        OnboardingContent.Children.Add(summary);

        var featureGrid = new UniformGrid
        {
            Columns = 2,
            Margin = new Thickness(-6, 16, -6, 0)
        };
        foreach (var feature in step.Features)
            featureGrid.Children.Add(BuildOnboardingFeature(feature));
        OnboardingContent.Children.Add(featureGrid);

        if (!string.IsNullOrWhiteSpace(step.CalloutText))
        {
            var callout = new Border
            {
                CornerRadius = new CornerRadius(16),
                Padding = new Thickness(14, 12, 14, 12),
                Margin = new Thickness(0, 16, 0, 0)
            };
            callout.SetResourceReference(Border.BackgroundProperty, "SurfaceBrush");
            var calloutPanel = new StackPanel();
            calloutPanel.Children.Add(new TextBlock
            {
                Text = step.CalloutTitle ?? string.Empty,
                Style = (Style)FindResource("EyebrowTextStyle"),
                FontSize = 9.5
            });
            var path = new TextBlock
            {
                Text = step.CalloutText,
                FontFamily = new FontFamily("Cascadia Mono, Consolas"),
                FontSize = 12.5,
                Margin = new Thickness(0, 5, 0, 0),
                TextWrapping = TextWrapping.Wrap
            };
            path.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondaryBrush");
            calloutPanel.Children.Add(path);
            callout.Child = calloutPanel;
            OnboardingContent.Children.Add(callout);
        }

        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
        {
            if (_onboardingActive) OnboardingNextButton.Focus();
        }));
    }

    private Border BuildOnboardingFeature(OnboardingFeature feature)
    {
        var border = new Border
        {
            CornerRadius = new CornerRadius(16),
            Padding = new Thickness(14, 12, 14, 12),
            Margin = new Thickness(6)
        };
        border.SetResourceReference(Border.BackgroundProperty, "SurfaceBrush");

        var row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(32) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var icon = new IconView
        {
            Data = (Geometry)FindResource(feature.IconKey),
            Width = 20,
            Height = 20,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 1, 0, 0)
        };
        icon.SetResourceReference(Control.ForegroundProperty, "AccentBrush");
        row.Children.Add(icon);

        var textPanel = new StackPanel();
        var featureTitle = new TextBlock
        {
            Text = feature.Title,
            FontFamily = (FontFamily)FindResource("TextFont"),
            FontSize = 12.5,
            FontWeight = FontWeights.SemiBold
        };
        featureTitle.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimaryBrush");
        textPanel.Children.Add(featureTitle);
        var description = new TextBlock
        {
            Text = feature.Text,
            Style = (Style)FindResource("SmallTextStyle"),
            FontSize = 11.5,
            LineHeight = 16,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 4, 0, 0)
        };
        textPanel.Children.Add(description);
        Grid.SetColumn(textPanel, 1);
        row.Children.Add(textPanel);
        border.Child = row;
        return border;
    }

    private void OnboardingBack_Click(object sender, RoutedEventArgs e)
    {
        if (!_onboardingActive || _onboardingStep == 0) return;
        _onboardingStep--;
        RenderOnboardingStep();
    }

    private void OnboardingNext_Click(object sender, RoutedEventArgs e)
    {
        if (!_onboardingActive) return;
        if (_onboardingStep < OnboardingSteps.Length - 1)
        {
            _onboardingStep++;
            RenderOnboardingStep();
            return;
        }
        CompleteOnboarding();
    }

    private void OnboardingHeader_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed) return;
        try
        {
            DragMove();
        }
        catch (InvalidOperationException)
        {
            // Die Maustaste wurde zwischenzeitlich losgelassen.
        }
    }

    private void CompleteOnboarding()
    {
        AppState.OnboardingCompleted = true;
        LocalStore.Save();
        _onboardingActive = false;
        OnboardingLayer.Visibility = Visibility.Collapsed;
        OnboardingContent.Children.Clear();
        Root.Visibility = Visibility.Visible;
        EnterMainWorkspace();
    }

    private void EnterMainWorkspace()
    {
        RefreshWorkspaceBrand();
        UpdateSidebarCounts();
        var startView = AppState.StartOnToday ? DemoView.Today : DemoView.Calendar;
        Navigate(startView, animate: true, animateIndicator: false);
        if (!_loadWarningShown && LocalStore.LoadWarning is { Length: > 0 } warning)
        {
            _loadWarningShown = true;
            Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,
                new Action(() => ShowNoticeDialog("Lokale Daten", warning)));
        }
        if (!_startupUpdateCheckStarted)
        {
            _startupUpdateCheckStarted = true;
            _ = RunStartupUpdateCheckAsync();
        }
    }

    private void Task_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(TaskItem.IsDone))
        {
            LocalStore.Save();
            Dispatcher.BeginInvoke(DispatcherPriority.DataBind, new Action(() =>
            {
                UpdateSidebarCounts();
                if (_currentView is TodayView todayView) todayView.RefreshDaySummary();
            }));
        }
    }

    private void AttachTaskHandlers()
    {
        foreach (var task in LocalData.Tasks)
        {
            task.PropertyChanged -= Task_PropertyChanged;
            task.PropertyChanged += Task_PropertyChanged;
        }
    }

    private void DetachTaskHandlers()
    {
        foreach (var task in LocalData.Tasks)
            task.PropertyChanged -= Task_PropertyChanged;
    }

    private void Tasks_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.OldItems is not null)
        {
            foreach (TaskItem task in e.OldItems)
                task.PropertyChanged -= Task_PropertyChanged;
        }
        if (e.NewItems is not null)
        {
            foreach (TaskItem task in e.NewItems)
                task.PropertyChanged += Task_PropertyChanged;
        }
    }

    private void LocalStore_SaveFailed(string message)
    {
        _lastSaveErrorMessage = message;
        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (_windowLoaded)
                ShowToast($"Speichern nicht möglich: {message}");
        }));
    }

    private void UpdateSidebarCounts()
    {
        NavTodayCount.Text = (LocalData.EventsToday.Count + LocalData.TasksDueToday.Count).ToString();
        NavNotesCount.Text = LocalData.Notes.Count.ToString();
        NavTasksCount.Text = LocalData.OpenTasks.Count.ToString();
        NavProjectsCount.Text = LocalData.Projects.Count.ToString();
        NavFilesCount.Text = LocalData.Files.Count.ToString();
    }

    public void RefreshWorkspaceBrand()
    {
        var name = string.IsNullOrWhiteSpace(AppState.WorkspaceName)
            ? "Dein persönlicher Raum"
            : AppState.WorkspaceName;
        Title = name == "Mein Klar" ? "Klar" : $"Klar – {name}";
    }

    // ==================================================================
    //  Seitenleiste: Ein-/Ausklappen und responsive Breite
    // ==================================================================

    private void MainWindow_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (!_windowLoaded) return;
        var narrow = ActualWidth < SidebarAutoCollapseWidth;
        if (narrow == _responsiveSidebarCollapsed) return;
        _responsiveSidebarCollapsed = narrow;
        SetSidebarCollapsed(narrow, animate: true);
    }

    private void SidebarCollapseButton_Click(object sender, RoutedEventArgs e)
        => SetSidebarCollapsed(!_sidebarCollapsed, animate: true);

    private void SetSidebarCollapsed(bool collapse, bool animate)
    {
        _sidebarCollapsed = collapse;
        UpdateSidebarCollapseState();
        ApplySidebarAppearance(collapse);

        var target = collapse ? CollapsedSidebarWidth : ExpandedSidebarWidth;
        var from = SidebarHost.ActualWidth > 0.5 ? SidebarHost.ActualWidth : SidebarHost.Width;
        SidebarHost.BeginAnimation(WidthProperty, null);
        SidebarHost.BeginAnimation(OpacityProperty, null);
        SidebarHost.Opacity = 1;
        SidebarHost.Width = target;
        if (animate && AppState.AnimationsEnabled && Math.Abs(from - target) >= 0.5)
        {
            SidebarHost.BeginAnimation(WidthProperty,
                MakeAnimation(from, target, 300, new CubicEase { EasingMode = EasingMode.EaseOut }));
        }
    }

    private void UpdateSidebarCollapseState()
    {
        CollapseIcon.Data = (Geometry)FindResource(_sidebarCollapsed ? "IcoChevronRight" : "IcoChevronLeft");
        var action = _sidebarCollapsed ? "Seitenleiste ausklappen" : "Seitenleiste einklappen";
        SidebarCollapseButton.ToolTip = action;
        AutomationProperties.SetName(SidebarCollapseButton, action);
    }

    /// <summary>
    /// Wechselt zwischen der breiten und der kompakten Seitenleiste. Die
    /// kompakte Variante zeigt nur Icons; Ordner und Zähler bleiben erhalten,
    /// werden aber ausgeblendet.
    /// </summary>
    private void ApplySidebarAppearance(bool compact)
    {
        var visible = compact ? Visibility.Collapsed : Visibility.Visible;
        SidebarFrame.Margin = compact ? new Thickness(10, 10, 10, 12) : new Thickness(16, 12, 14, 14);
        SidebarCollapseButton.HorizontalAlignment = compact ? HorizontalAlignment.Center : HorizontalAlignment.Right;
        TopSearchPanel.Width = !compact && ActualWidth < SidebarAutoCollapseWidth
            ? NarrowExpandedSearchWidth
            : RegularSearchWidth;

        foreach (var entry in _navEntries)
        {
            entry.Label.Visibility = visible;
            if (entry.CounterHost is not null) entry.CounterHost.Visibility = visible;
            entry.Button.HorizontalContentAlignment = compact ? HorizontalAlignment.Center : HorizontalAlignment.Stretch;
            entry.Button.Padding = compact ? new Thickness(10, 0, 10, 0) : new Thickness(12, 0, 12, 0);
        }

        FilesSection.Visibility = visible;
        StorageBadge.Visibility = visible;
        SettingsLabel.Visibility = visible;
        SettingsButton.HorizontalContentAlignment = compact ? HorizontalAlignment.Center : HorizontalAlignment.Stretch;
        SettingsButton.Padding = compact ? new Thickness(10, 0, 10, 0) : new Thickness(12, 0, 12, 0);
        SettingsNavHeading.Visibility = visible;
        SettingsBackLabel.Visibility = visible;
        SettingsBackButton.HorizontalContentAlignment = compact ? HorizontalAlignment.Center : HorizontalAlignment.Stretch;
        SettingsBackButton.Padding = compact ? new Thickness(10, 0, 10, 0) : new Thickness(12, 0, 12, 0);
        foreach (var entry in _settingsEntries)
        {
            entry.Label.Visibility = visible;
            entry.Button.HorizontalContentAlignment = compact ? HorizontalAlignment.Center : HorizontalAlignment.Stretch;
            entry.Button.Padding = compact ? new Thickness(10, 0, 10, 0) : new Thickness(12, 0, 12, 0);
        }
    }

    private void TopBarHost_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed) return;
        var source = e.OriginalSource as DependencyObject;
        if (IsWithin(source, TopSearchPanel) || IsWithin(source, TopActions))
            return;
        try
        {
            DragMove();
        }
        catch (InvalidOperationException)
        {
            // Die Maustaste wurde zwischenzeitlich losgelassen.
        }
    }

    private void BuildFolderEntries()
    {
        FolderList.Children.Clear();
        _folderEntries.Clear();
        var folderIcon = (Geometry)FindResource("IcoFolder");
        var chevron = (Geometry)FindResource("IcoChevronRight");
        var textFont = (FontFamily)FindResource("TextFont");
        var style = (Style)FindResource("FolderButtonStyle");

        if (LocalData.Folders.Count == 0)
        {
            FolderList.Children.Add(new TextBlock
            {
                Text = "Noch keine Ordner. Lege mit dem Plus daneben deinen ersten Ordner an.",
                Style = (Style)FindResource("SmallTextStyle"),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(11, 8, 11, 10)
            });
            return;
        }

        foreach (var folder in LocalData.Folders)
        {
            var icon = new IconView
            {
                Data = folderIcon, Width = 18, Height = 18,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center
            };
            icon.SetResourceReference(Control.ForegroundProperty, "TextSecondaryBrush");

            var label = new TextBlock
            {
                Text = folder, FontFamily = textFont, FontSize = 12.5, FontWeight = FontWeights.Medium,
                VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis
            };
            label.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondaryBrush");

            var arrow = new IconView
            {
                Data = chevron, Width = 12, Height = 12,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center, Opacity = 0.55
            };
            arrow.SetResourceReference(Control.ForegroundProperty, "TextTertiaryBrush");

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.Children.Add(icon);
            Grid.SetColumn(label, 1);
            grid.Children.Add(label);
            Grid.SetColumn(arrow, 2);
            grid.Children.Add(arrow);

            var button = new Button
            {
                Style = style, Content = grid, Tag = folder, Height = 38
            };
            AutomationProperties.SetName(button, $"Ordner {folder}");
            button.Click += Folder_Click;
            FolderList.Children.Add(button);
            _folderEntries.Add(new FolderEntry { Folder = folder, Button = button, Icon = icon, Label = label });
        }
    }

    private void SetNavEntryActive(NavEntry entry, bool active)
    {
        if (active)
        {
            entry.Icon.Foreground = (Brush)FindResource("AccentBrush");
            entry.Label.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimaryBrush");
            entry.Label.FontWeight = FontWeights.SemiBold;
            entry.Button.SetResourceReference(Control.BackgroundProperty, "SelectedBgBrush");
        }
        else
        {
            entry.Icon.SetResourceReference(Control.ForegroundProperty, "TextSecondaryBrush");
            entry.Label.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondaryBrush");
            entry.Label.FontWeight = FontWeights.Medium;
            entry.Button.Background = Brushes.Transparent;
        }
    }

    private void SetFolderEntriesState(bool foldersActive)
    {
        var accent = (Brush)FindResource("AccentBrush");
        foreach (var entry in _folderEntries)
        {
            var active = foldersActive && entry.Folder == AppState.CurrentFolder;
            if (active)
            {
                entry.Icon.Foreground = accent;
                entry.Label.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimaryBrush");
                entry.Label.FontWeight = FontWeights.SemiBold;
                entry.Button.SetResourceReference(Control.BackgroundProperty, "SelectedBgBrush");
            }
            else
            {
                entry.Icon.SetResourceReference(Control.ForegroundProperty, "TextSecondaryBrush");
                entry.Label.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondaryBrush");
                entry.Label.FontWeight = FontWeights.Medium;
                entry.Button.Background = Brushes.Transparent;
            }
        }
    }

    private void UpdateNavSelection(DemoView view, bool animateIndicator)
    {
        var isFiles = view == DemoView.Files;
        var isSettings = view == DemoView.Settings;
        foreach (var entry in _navEntries)
        {
            SetNavEntryActive(entry, !isSettings && entry.View == view);
        }
        SetFolderEntriesState(isFiles);
        SetTopActionActive(SettingsButton, SettingsGearIcon, SettingsLabel, isSettings);
        MainSidebarContent.Visibility = isSettings ? Visibility.Collapsed : Visibility.Visible;
        SettingsSidebarContent.Visibility = isSettings ? Visibility.Visible : Visibility.Collapsed;
        if (isSettings) UpdateSettingsCategorySelection(AppState.SettingsCategory);
    }

    private void UpdateSettingsCategorySelection(SettingsCategory selectedCategory)
    {
        foreach (var entry in _settingsEntries)
        {
            SetTopActionActive(entry.Button, entry.Icon, entry.Label, entry.Category == selectedCategory);
        }
    }

    private void SetTopActionActive(Button button, IconView icon, TextBlock label, bool active)
    {
        if (active)
        {
            icon.Foreground = (Brush)FindResource("AccentBrush");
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

    private void Nav_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string tag } && Enum.TryParse<DemoView>(tag, out var view))
            Navigate(view);
    }

    private void Folder_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string folder })
            Navigate(DemoView.Files, folder);
    }

    private void AddFolder_Click(object sender, RoutedEventArgs e)
    {
        OpenAddFolderDialog();
    }

    private void OpenAddFolderDialog()
    {
        if (_dialogOpen) return;
        var nameBox = NewTextBox(string.Empty);
        var body = new StackPanel();
        body.Children.Add(Field("NAME DES ORDNERS", nameBox, 10));
        body.Children.Add(new TextBlock
        {
            Text = "Der Ordner erscheint in der Seitenleiste unter „Dateien“. Seine Dateien bleiben ausschließlich auf diesem Gerät.",
            Style = (Style)FindResource("SmallTextStyle"),
            TextWrapping = TextWrapping.Wrap
        });
        var buttons = new List<Button>
        {
            DialogButton("Abbrechen", false, CloseDialog),
            DialogButton("Ordner anlegen", true, () =>
            {
                var name = nameBox.Text.Trim();
                if (name.Length == 0)
                {
                    ShowToast("Bitte gib einen Namen für den Ordner ein.");
                    nameBox.Focus();
                    return;
                }
                if (LocalData.Folders.Contains(name, StringComparer.OrdinalIgnoreCase))
                {
                    ShowToast($"Der Ordner „{name}“ existiert bereits.");
                    nameBox.Focus();
                    return;
                }

                LocalData.Folders.Add(name);
                var saved = LocalStore.Save();
                CloseDialog();
                BuildFolderEntries();
                if (AppState.CurrentView == DemoView.Files)
                    Navigate(DemoView.Files, name);
                ShowToast(saved ? $"Ordner „{name}“ wurde angelegt." : "Der Ordner konnte nicht gespeichert werden.");
            })
        };
        ShowDialog("NEUER ORDNER", "Wie soll er heißen?", body, "Wird automatisch lokal gespeichert", buttons);
    }

    public void AddFileFromDisk()
    {
        if (string.IsNullOrWhiteSpace(AppState.CurrentFolder) ||
            !LocalData.Folders.Contains(AppState.CurrentFolder, StringComparer.OrdinalIgnoreCase))
        {
            ShowToast("Lege zuerst in der Seitenleiste unter „Dateien“ einen Ordner an.");
            return;
        }

        var picker = new OpenFileDialog
        {
            Title = "Datei zu Klar hinzufügen",
            Filter = "Alle Dateien (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false
        };
        if (picker.ShowDialog(this) != true) return;

        try
        {
            var item = LocalStore.ImportFile(picker.FileName, AppState.CurrentFolder);
            LocalData.Files.Add(item);
            var saved = LocalStore.Save();
            RefreshCurrentView();
            ShowToast(saved
                ? $"„{item.Title}“ wurde lokal gespeichert."
                : "Die Datei wurde kopiert, aber der Eintrag konnte nicht gespeichert werden.");
        }
        catch (Exception ex)
        {
            ShowNoticeDialog("DATEI HINZUFÜGEN", "Datei konnte nicht hinzugefügt werden", ex.Message);
        }
    }

    public void OpenStoredFile(FileItem file)
    {
        try
        {
            var path = LocalStore.GetStoredFilePath(file.StoredFileName);
            if (!File.Exists(path))
            {
                ShowNoticeDialog("DATEI NICHT GEFUNDEN", file.Title,
                    "Die Datei wurde im lokalen Datenordner nicht gefunden. Füge sie bei Bedarf erneut hinzu.");
                return;
            }

            Process.Start(new ProcessStartInfo
            {
                FileName = path,
                UseShellExecute = true,
                WorkingDirectory = Path.GetDirectoryName(path) ?? string.Empty
            });
        }
        catch (Exception ex)
        {
            ShowNoticeDialog("DATEI ÖFFNEN", "Datei konnte nicht geöffnet werden", ex.Message);
        }
    }

    // ==================================================================
    //  Navigation und View-Wechsel
    // ==================================================================

    private void Navigate(DemoView view, string? folder = null, bool animate = true, bool animateIndicator = true)
    {
        if (view == DemoView.Settings)
        {
            OpenSettings();
            return;
        }

        _inSettings = false;
        if (view == DemoView.Files)
        {
            var chosen = folder ?? AppState.CurrentFolder;
            if (!LocalData.Folders.Contains(chosen, StringComparer.OrdinalIgnoreCase))
                chosen = LocalData.Folders.FirstOrDefault() ?? string.Empty;
            else
                chosen = LocalData.Folders.First(f => f.Equals(chosen, StringComparison.OrdinalIgnoreCase));
            AppState.CurrentFolder = chosen;
        }

        CloseSearch(true);
        AppState.CurrentView = view;
        _currentView = view switch
        {
            DemoView.Today => new TodayView(),
            DemoView.Calendar => new CalendarView(),
            DemoView.Notes => new NotesView(),
            DemoView.Tasks => new TasksView(),
            DemoView.Projects => new ProjectsView(),
            DemoView.Files => new FilesView(AppState.CurrentFolder),
            _ => new TodayView()
        };
        ViewHost.Content = _currentView;
        UpdateTopPrimaryAction(view);
        UpdateNavSelection(view, animateIndicator);
        if (animate) PlayReveal(_currentView);
    }

    /// <summary>
    /// Die kontrastreiche Hauptaktion oben rechts bleibt für jeden Bereich dieselbe
    /// Schaltfläche, legt aber den passenden Eintrag für die aktuelle Ansicht an.
    /// </summary>
    private void TopPrimaryButton_Click(object sender, RoutedEventArgs e)
    {
        switch (AppState.CurrentView)
        {
            case DemoView.Today:
                OpenEventDialog(null, DateTime.Today);
                break;
            case DemoView.Calendar when _currentView is CalendarView calendar:
                OpenEventDialog(null, calendar.SelectedDate);
                break;
            case DemoView.Notes:
                OpenNoteDialog(null);
                break;
            case DemoView.Tasks:
                OpenTaskDialog(null);
                break;
            case DemoView.Projects:
                OpenProjectDialog(null);
                break;
            case DemoView.Files:
                AddFileFromDisk();
                break;
        }
    }

    private void UpdateTopPrimaryAction(DemoView view)
    {
        var (label, actionName) = view switch
        {
            DemoView.Today => ("Eintrag", "Neuen Eintrag anlegen"),
            DemoView.Calendar => ("Termin", "Neuen Termin eintragen"),
            DemoView.Notes => ("Neue Notiz", "Neue Notiz anlegen"),
            DemoView.Tasks => ("Aufgabe", "Neue Aufgabe anlegen"),
            DemoView.Projects => ("Projekt", "Neues Projekt anlegen"),
            DemoView.Files => ("Datei", "Datei hinzufügen"),
            _ => ("Eintrag", "Neuen Eintrag anlegen")
        };
        TopPrimaryLabel.Text = label;
        TopPrimaryButton.ToolTip = actionName;
        AutomationProperties.SetName(TopPrimaryButton, actionName);
        TopPrimaryButton.Visibility = view == DemoView.Settings ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>Staggered entrance for every element marked with Motion.Reveal inside root.</summary>
    public void PlayReveal(DependencyObject root)
    {
        if (!AppState.AnimationsEnabled) return;
        // Nach dem Layout, aber noch vor dem nächsten Frame starten. Ein
        // zusätzlicher Loaded-Umlauf würde den Inhalt kurz fertig anzeigen.
        Dispatcher.BeginInvoke(DispatcherPriority.Render, new Action(() => PlayRevealCore(root)));
    }

    private void PlayRevealCore(DependencyObject root)
    {
        if (!AppState.AnimationsEnabled || !_windowLoaded) return;
        if (root is FrameworkElement rootElement)
        {
            if (!rootElement.IsVisible) return;
            // Vor dem ersten Frame messen, damit die Vorlagen und Karten bereits
            // im VisualTree liegen und die Startwerte rechtzeitig gesetzt werden.
            rootElement.UpdateLayout();
        }

        var targets = new List<FrameworkElement>();
        if (root is FrameworkElement self && Motion.GetReveal(self) && self.IsVisible) targets.Add(self);
        foreach (var child in Motion.FindVisualChildren<FrameworkElement>(root))
        {
            if (Motion.GetReveal(child) && child.IsVisible) targets.Add(child);
        }

        var index = 0;
        foreach (var element in targets)
        {
            var (_, translate) = Motion.EnsureMotionTransforms(element);
            if (element.RenderTransform is TransformGroup group && !group.IsFrozen)
                element.RenderTransformOrigin = new Point(0.5, 0.5);

            // Eine laufende Animation darf keine alten Werte hinterlassen.
            // Die Zielwerte kommen aus dem Style (inkl. DataTrigger), nicht aus
            // einem möglicherweise gerade animierten Zwischenwert.
            element.BeginAnimation(OpacityProperty, null);
            translate.BeginAnimation(TranslateTransform.YProperty, null);
            element.ClearValue(OpacityProperty);
            translate.ClearValue(TranslateTransform.YProperty);
            var targetOpacity = element.Opacity;
            var targetY = translate.Y;

            // Schon während der Verzögerung unsichtbar bleiben. Ohne diese
            // lokalen Startwerte würde WPF das Element bis zum BeginTime fertig
            // anzeigen und danach auf 0 zurücksetzen – das sichtbare Flackern.
            element.Opacity = 0;
            translate.Y = targetY + 16;

            var generation = (int)element.GetValue(RevealGenerationProperty) + 1;
            element.SetValue(RevealGenerationProperty, generation);
            var delay = TimeSpan.FromMilliseconds(Math.Min(index * 38, 420));
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            var opacity = new DoubleAnimation
            {
                To = targetOpacity,
                Duration = TimeSpan.FromMilliseconds(360),
                BeginTime = delay,
                EasingFunction = ease,
                FillBehavior = FillBehavior.HoldEnd
            };
            var slide = new DoubleAnimation
            {
                From = targetY + 16,
                To = targetY,
                Duration = TimeSpan.FromMilliseconds(430),
                BeginTime = delay,
                EasingFunction = ease,
                FillBehavior = FillBehavior.HoldEnd
            };
            slide.Completed += (_, _) => CompleteReveal(element, translate, generation);
            element.BeginAnimation(OpacityProperty, opacity);
            translate.BeginAnimation(TranslateTransform.YProperty, slide);
            index++;
        }
    }

    private void CompleteReveal(FrameworkElement element, TranslateTransform translate, int generation)
    {
        if ((int)element.GetValue(RevealGenerationProperty) != generation) return;

        element.BeginAnimation(OpacityProperty, null);
        translate.BeginAnimation(TranslateTransform.YProperty, null);
        element.ClearValue(OpacityProperty);
        translate.ClearValue(TranslateTransform.YProperty);
    }

    // ==================================================================
    //  Einstellungen
    // ==================================================================

    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        if (!_inSettings) OpenSettings();
    }

    private void SettingsBack_Click(object sender, RoutedEventArgs e) => LeaveSettings();

    private void SettingsCategory_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: string tag } ||
            !Enum.TryParse<SettingsCategory>(tag, out var category))
            return;

        if (!_inSettings) OpenSettings();
        if (_settingsView is null || AppState.SettingsCategory == category)
        {
            UpdateSettingsCategorySelection(category);
            return;
        }

        _settingsView.ShowCategory(category, animate: true);
        UpdateSettingsCategorySelection(category);
    }

    private void OpenSettings()
    {
        if (_inSettings) return;
        _inSettings = true;
        _returnView = AppState.CurrentView is DemoView.Settings ? DemoView.Today : AppState.CurrentView;
        AppState.CurrentView = DemoView.Settings;
        CloseSearch(true);
        _settingsView ??= new SettingsView();
        _settingsView.SyncFromAppState();
        _settingsView.SetUpdateStatus(_updateStatus);
        _settingsView.SetUpdateBusy(_updateCheckInProgress);
        _settingsView.ShowCategory(AppState.SettingsCategory, false);
        ViewHost.Content = _settingsView;
        _currentView = _settingsView;
        UpdateTopPrimaryAction(DemoView.Settings);
        UpdateNavSelection(DemoView.Settings, false);
        PlayReveal(_settingsView);
    }

    /// <summary>Wird vom Zurück-Pfeil in den Einstellungen aufgerufen.</summary>
    public void LeaveSettings()
    {
        if (!_inSettings) return;
        _inSettings = false;
        var target = _returnView == DemoView.Settings ? DemoView.Today : _returnView;
        Navigate(target, target == DemoView.Files ? AppState.CurrentFolder : null);
    }

    // ==================================================================
    //  Suche in der oberen Leiste
    // ==================================================================

    private void FocusTopSearch()
    {
        if (_dialogOpen || _onboardingActive) return;
        TopSearchBox.Focus();
        Keyboard.Focus(TopSearchBox);
        TopSearchBox.SelectAll();
    }

    private void TopSearchBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        var query = TopSearchBox.Text;
        var first = LocalData.Search(query).FirstOrDefault();
        if (first is not null)
        {
            e.Handled = true;
            ActivateSearchItem(first);
        }
        else if (query.Trim().Length > 0)
        {
            e.Handled = true;
        }
    }

    private void TopSearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_suppressSearchChange) return;
        var query = TopSearchBox.Text;
        TopSearchPlaceholder.Visibility = query.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (string.IsNullOrWhiteSpace(query))
        {
            SearchResultsCard.Visibility = Visibility.Collapsed;
            SearchResultsList.Children.Clear();
            return;
        }
        PopulateSearchResults(query);
    }

    private void CloseSearch(bool clear)
    {
        SearchResultsCard.Visibility = Visibility.Collapsed;
        if (clear) ClearSearchText();
    }

    private void ClearSearchText()
    {
        _suppressSearchChange = true;
        TopSearchBox.Text = string.Empty;
        _suppressSearchChange = false;
        TopSearchPlaceholder.Visibility = Visibility.Visible;
        SearchResultsList.Children.Clear();
        SearchResultsCard.Visibility = Visibility.Collapsed;
    }

    private void PopulateSearchResults(string query)
    {
        var results = LocalData.Search(query).Take(6).ToList();
        SearchResultsList.Children.Clear();

        SearchResultsTitle.Text = $"SUCHERGEBNISSE · „{query.Trim().ToUpperInvariant()}“";
        SearchResultsCount.Text = results.Count == 1 ? "1 Treffer" : $"{results.Count} Treffer";
        if (results.Count == 0)
        {
            SearchResultsList.Children.Add(new TextBlock
            {
                Text = $"Keine Treffer für „{query.Trim()}“. Versuch es mit einem anderen Begriff.",
                Style = (Style)FindResource("BodyTextStyle"),
                Margin = new Thickness(10, 12, 10, 12)
            });
        }
        foreach (var result in results)
            SearchResultsList.Children.Add(BuildSearchResultButton(result));

        var wasHidden = SearchResultsCard.Visibility != Visibility.Visible;
        SearchResultsCard.Visibility = Visibility.Visible;
        if (wasHidden)
        {
            SearchResultsCard.BeginAnimation(OpacityProperty, null);
            SearchResultsTranslate.BeginAnimation(TranslateTransform.YProperty, null);
            SearchResultsTranslate.Y = 0;
            if (AppState.AnimationsEnabled)
            {
                SearchResultsCard.Opacity = 0;
                AnimateOpacityNow(SearchResultsCard, 1, 160);
                SearchResultsTranslate.BeginAnimation(TranslateTransform.YProperty,
                    new DoubleAnimation(7, 0, TimeSpan.FromMilliseconds(200))
                    {
                        EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
                        FillBehavior = FillBehavior.Stop
                    });
            }
            else
            {
                SearchResultsCard.Opacity = 1;
            }
        }
    }

    private Button BuildSearchResultButton(SearchItem item)
    {
        var accent = (Brush)FindResource("AccentBrush");
        var textFont = (FontFamily)FindResource("TextFont");
        var icon = new IconView
        {
            Data = (Geometry)FindResource(item.IconKey), Width = 19, Height = 19,
            Foreground = accent, HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center
        };
        var title = new TextBlock
        {
            Text = item.Title, FontFamily = textFont, FontSize = 13, FontWeight = FontWeights.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        title.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimaryBrush");
        var subtitle = new TextBlock
        {
            Text = item.Subtitle, Style = (Style)FindResource("SmallTextStyle"),
            Margin = new Thickness(0, 2, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis
        };
        var textStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        textStack.Children.Add(title);
        textStack.Children.Add(subtitle);

        var pill = new Border
        {
            Background = (Brush)FindResource("ChipBgBrush"), CornerRadius = new CornerRadius(7),
            Padding = new Thickness(7, 3, 7, 3), VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        pill.SetResourceReference(Border.BackgroundProperty, "ChipBgBrush");
        var kind = new TextBlock { Text = item.Kind, Style = (Style)FindResource("TagTextStyle"), FontSize = 10.5 };
        pill.Child = kind;

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.Children.Add(icon);
        Grid.SetColumn(textStack, 1);
        grid.Children.Add(textStack);
        Grid.SetColumn(pill, 2);
        grid.Children.Add(pill);

        var button = new Button
        {
            Style = (Style)FindResource("NavButtonStyle"), Height = 52, Padding = new Thickness(8, 0, 8, 0),
            HorizontalContentAlignment = HorizontalAlignment.Stretch, Content = grid, Tag = item,
            Margin = new Thickness(0, 1, 0, 1)
        };
        AutomationProperties.SetName(button, $"{item.Kind}: {item.Title}");
        button.Click += SearchResult_Click;
        return button;
    }

    private void SearchResult_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: SearchItem item })
            ActivateSearchItem(item);
    }

    private void ActivateSearchItem(SearchItem item)
    {
        CloseSearch(true);
        Navigate(item.TargetView, item.TargetView == DemoView.Files ? item.Folder : null);
    }

    private void Window_PreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (_onboardingActive) return;
        var source = e.OriginalSource as DependencyObject;
        if (SearchResultsCard.Visibility == Visibility.Visible &&
            !IsWithin(source, TopSearchPanel) && !IsWithin(source, SearchResultsCard))
        {
            CloseSearch(true);
        }
    }

    // ==================================================================
    //  Dialoge
    // ==================================================================

    public void OpenEventDialog(CalendarEvent? existing, DateTime? defaultDate)
    {
        if (_dialogOpen) return;
        var date = existing?.Start.Date ?? defaultDate ?? DateTime.Today;
        var titleBox = NewTextBox(existing?.Title ?? string.Empty);
        var dateBox = NewTextBox(date.ToString("dd.MM.yyyy", GermanFormat.Culture));
        var fromBox = NewTextBox(existing?.Start.ToString("HH:mm") ?? "10:00");
        var toBox = NewTextBox(existing?.End.ToString("HH:mm") ?? "11:00");
        var placeBox = NewTextBox(existing?.Place ?? string.Empty);
        var kindBox = NewTextBox(existing?.Kind ?? "Persönlich");
        var noteBox = NewTextBox(existing?.Note ?? string.Empty, multiline: true, height: 94);

        var row = new Grid { Margin = new Thickness(0, 0, 0, 14) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.25, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.8, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.8, GridUnitType.Star) });
        var dateField = Field("DATUM", dateBox, 0);
        dateField.Margin = new Thickness(0, 0, 7, 0);
        var fromField = Field("VON", fromBox, 0);
        fromField.Margin = new Thickness(3.5, 0, 3.5, 0);
        var toField = Field("BIS", toBox, 0);
        toField.Margin = new Thickness(7, 0, 0, 0);
        Grid.SetColumn(fromField, 1);
        Grid.SetColumn(toField, 2);
        row.Children.Add(dateField);
        row.Children.Add(fromField);
        row.Children.Add(toField);

        var body = new StackPanel();
        body.Children.Add(Field("TITEL", titleBox, 14));
        body.Children.Add(row);
        body.Children.Add(Field("ORT", placeBox, 14));
        body.Children.Add(Field("KATEGORIE", kindBox, 14));
        body.Children.Add(Field("NOTIZ", noteBox, 0));

        var buttons = new List<Button>();
        if (existing is not null)
        {
            buttons.Add(DialogButton("Löschen", false, () => DeleteEvent(existing), "IcoTrash"));
        }
        buttons.Add(DialogButton("Abbrechen", false, CloseDialog));
        buttons.Add(DialogButton(existing is null ? "Termin anlegen" : "Termin speichern", true, () =>
        {
            var title = titleBox.Text.Trim();
            if (title.Length == 0)
            {
                ShowToast("Bitte gib einen Titel für den Termin ein.");
                titleBox.Focus();
                return;
            }
            if (!TryParseDate(dateBox.Text, out var day))
            {
                ShowToast("Bitte gib das Datum im Format TT.MM.JJJJ ein.");
                dateBox.Focus();
                return;
            }
            if (!TryParseTime(fromBox.Text, out var startTime) || !TryParseTime(toBox.Text, out var endTime))
            {
                ShowToast("Bitte gib die Uhrzeiten im Format HH:MM ein.");
                fromBox.Focus();
                return;
            }

            var start = day.Date + startTime;
            var end = day.Date + endTime;
            if (end <= start)
            {
                ShowToast("Die Endzeit muss nach der Startzeit liegen.");
                toBox.Focus();
                return;
            }

            var kind = kindBox.Text.Trim();
            var updated = new CalendarEvent(
                existing?.Id ?? Guid.NewGuid(),
                start,
                end,
                title,
                placeBox.Text.Trim(),
                kind.Length == 0 ? "Allgemein" : kind,
                noteBox.Text.Trim());

            if (existing is not null)
            {
                var current = LocalData.Events.FirstOrDefault(e => e.Id == existing.Id);
                if (current is not null) LocalData.Events.Remove(current);
            }
            var insertIndex = 0;
            while (insertIndex < LocalData.Events.Count && LocalData.Events[insertIndex].Start <= start)
                insertIndex++;
            LocalData.Events.Insert(insertIndex, updated);

            var saved = LocalStore.Save();
            CloseDialog();
            RefreshCurrentView();
            ShowToast(saved
                ? (existing is null ? "Termin wurde gespeichert." : "Termin wurde aktualisiert.")
                : "Der Termin konnte nicht gespeichert werden. Bitte prüfe den Speicherplatz.");
        }));

        ShowDialog(existing is null ? "NEUER TERMIN" : "TERMIN BEARBEITEN",
            existing is null ? "Was steht an?" : "Termin anpassen",
            body, "Wird automatisch lokal gespeichert", buttons);
    }

    private void DeleteEvent(CalendarEvent existing)
    {
        var item = LocalData.Events.FirstOrDefault(e => e.Id == existing.Id);
        if (item is not null) LocalData.Events.Remove(item);
        var saved = LocalStore.Save();
        CloseDialog();
        RefreshCurrentView();
        ShowToast(saved ? "Termin wurde gelöscht." : "Der Termin konnte nicht gelöscht werden.");
    }

    public void OpenNoteDialog(NoteItem? existing)
    {
        if (_dialogOpen) return;
        var titleBox = NewTextBox(existing?.Title ?? string.Empty);
        var contentBox = NewTextBox(existing?.Excerpt ?? string.Empty, multiline: true, height: 150);
        var tagBox = NewTextBox(existing?.Tag ?? "Persönlich");
        var pinRow = CreateToggleRow("Auf der Heute-Seite anpinnen", existing?.Pinned ?? false, out var pinToggle);

        var body = new StackPanel();
        body.Children.Add(Field("TITEL", titleBox, 14));
        body.Children.Add(Field("NOTIZ", contentBox, 14));
        body.Children.Add(Field("TAG", tagBox, 12));
        body.Children.Add(pinRow);

        var buttons = new List<Button>();
        if (existing is not null)
        {
            buttons.Add(DialogButton("Löschen", false, () => DeleteNote(existing), "IcoTrash"));
        }
        buttons.Add(DialogButton("Abbrechen", false, CloseDialog));
        buttons.Add(DialogButton(existing is null ? "Notiz anlegen" : "Notiz speichern", true, () =>
        {
            var title = titleBox.Text.Trim();
            if (title.Length == 0)
            {
                ShowToast("Bitte gib einen Titel für die Notiz ein.");
                titleBox.Focus();
                return;
            }

            var tag = tagBox.Text.Trim();
            var updated = new NoteItem(
                existing?.Id ?? Guid.NewGuid(),
                title,
                contentBox.Text.Trim(),
                tag.Length == 0 ? "Persönlich" : tag,
                DateTime.Now,
                pinToggle.IsChecked == true);

            if (existing is not null)
            {
                var index = -1;
                for (var i = 0; i < LocalData.Notes.Count; i++)
                {
                    if (LocalData.Notes[i].Id != existing.Id) continue;
                    index = i;
                    break;
                }
                if (index >= 0) LocalData.Notes[index] = updated;
                else LocalData.Notes.Insert(0, updated);
            }
            else
            {
                LocalData.Notes.Insert(0, updated);
            }

            var saved = LocalStore.Save();
            CloseDialog();
            RefreshCurrentView();
            ShowToast(saved
                ? (existing is null ? "Notiz wurde gespeichert." : "Notiz wurde aktualisiert.")
                : "Die Notiz konnte nicht gespeichert werden. Bitte prüfe den Speicherplatz.");
        }));

        ShowDialog(existing is null ? "NEUE NOTIZ" : "NOTIZ BEARBEITEN",
            existing is null ? "Was möchtest du festhalten?" : "Gedanke bearbeiten",
            body, "Wird automatisch lokal gespeichert", buttons);
    }

    private void DeleteNote(NoteItem existing)
    {
        var item = LocalData.Notes.FirstOrDefault(n => n.Id == existing.Id);
        if (item is not null) LocalData.Notes.Remove(item);
        var saved = LocalStore.Save();
        CloseDialog();
        RefreshCurrentView();
        ShowToast(saved ? "Notiz wurde gelöscht." : "Die Notiz konnte nicht gelöscht werden.");
    }

    public void OpenTaskDialog(TaskItem? existing)
    {
        if (_dialogOpen) return;
        var titleBox = NewTextBox(existing?.Title ?? string.Empty);
        var detailBox = NewTextBox(existing?.Detail ?? string.Empty, multiline: true, height: 78);
        var dueBox = NewTextBox((existing?.Due ?? DateTime.Today).ToString("dd.MM.yyyy", GermanFormat.Culture));
        var areaBox = NewTextBox(existing?.Area ?? "Persönlich");

        var row = new Grid { Margin = new Thickness(0, 0, 0, 14) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var dueField = Field("FÄLLIG AM", dueBox, 0);
        dueField.Margin = new Thickness(0, 0, 7, 0);
        var areaField = Field("BEREICH", areaBox, 0);
        areaField.Margin = new Thickness(7, 0, 0, 0);
        Grid.SetColumn(areaField, 1);
        row.Children.Add(dueField);
        row.Children.Add(areaField);

        var body = new StackPanel();
        body.Children.Add(Field("AUFGABE", titleBox, 14));
        body.Children.Add(Field("DETAILS", detailBox, 14));
        body.Children.Add(row);

        var buttons = new List<Button>
        {
            DialogButton("Abbrechen", false, CloseDialog),
            DialogButton(existing is null ? "Aufgabe anlegen" : "Aufgabe speichern", true, () =>
            {
                var title = titleBox.Text.Trim();
                if (title.Length == 0)
                {
                    ShowToast("Bitte gib einen Titel für die Aufgabe ein.");
                    titleBox.Focus();
                    return;
                }
                if (!TryParseDate(dueBox.Text, out var due))
                {
                    ShowToast("Bitte gib das Fälligkeitsdatum im Format TT.MM.JJJJ ein.");
                    dueBox.Focus();
                    return;
                }

                var area = areaBox.Text.Trim();
                var updated = new TaskItem
                {
                    Id = existing?.Id ?? Guid.NewGuid(),
                    Title = title,
                    Detail = detailBox.Text.Trim(),
                    Area = area.Length == 0 ? "Allgemein" : area,
                    Due = due.Date,
                    IsDone = existing?.IsDone ?? false
                };

                if (existing is not null)
                {
                    var index = -1;
                    for (var i = 0; i < LocalData.Tasks.Count; i++)
                    {
                        if (LocalData.Tasks[i].Id != existing.Id) continue;
                        index = i;
                        break;
                    }
                    if (index >= 0) LocalData.Tasks[index] = updated;
                    else LocalData.Tasks.Insert(0, updated);
                }
                else
                {
                    LocalData.Tasks.Insert(0, updated);
                }

                var saved = LocalStore.Save();
                CloseDialog();
                RefreshCurrentView();
                ShowToast(saved
                    ? (existing is null ? "Aufgabe wurde gespeichert." : "Aufgabe wurde aktualisiert.")
                    : "Die Aufgabe konnte nicht gespeichert werden. Bitte prüfe den Speicherplatz.");
            })
        };
        ShowDialog(existing is null ? "NEUE AUFGABE" : "AUFGABE BEARBEITEN",
            existing is null ? string.Empty : "Aufgabe anpassen",
            body, "Wird automatisch lokal gespeichert", buttons);
    }

    public void OpenProjectDialog(ProjectItem? existing)
    {
        if (_dialogOpen) return;
        var titleBox = NewTextBox(existing?.Title ?? string.Empty);
        var ideaBox = NewTextBox(existing?.Description ?? string.Empty, multiline: true, height: 108);
        var status = existing?.Status ?? "In Arbeit";
        var statusRadios = new List<RadioButton>();
        var statusRow = CreateStatusRow(status, statusRadios);
        var nextStepBox = NewTextBox(existing?.NextStep ?? "Ersten Schritt festlegen");
        var horizonBox = NewTextBox(existing?.Horizon ?? "Diese Woche");
        var progressBox = NewTextBox((existing?.Progress ?? 0).ToString(CultureInfo.InvariantCulture));

        var metaRow = new Grid { Margin = new Thickness(0, 0, 0, 14) };
        metaRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        metaRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var horizonField = Field("HORIZONT", horizonBox, 0);
        horizonField.Margin = new Thickness(0, 0, 7, 0);
        var progressField = Field("FORTSCHRITT IN %", progressBox, 0);
        progressField.Margin = new Thickness(7, 0, 0, 0);
        Grid.SetColumn(progressField, 1);
        metaRow.Children.Add(horizonField);
        metaRow.Children.Add(progressField);

        var body = new StackPanel();
        body.Children.Add(Field("PROJEKT", titleBox, 14));
        body.Children.Add(Field("IDEE", ideaBox, 14));
        body.Children.Add(Field("NÄCHSTER SCHRITT", nextStepBox, 14));
        body.Children.Add(metaRow);
        body.Children.Add(statusRow);

        var buttons = new List<Button>();
        if (existing is not null)
            buttons.Add(DialogButton("Löschen", false, () => DeleteProject(existing), "IcoTrash"));
        buttons.Add(DialogButton("Abbrechen", false, CloseDialog));
        buttons.Add(DialogButton(existing is null ? "Projekt anlegen" : "Projekt speichern", true, () =>
        {
            var title = titleBox.Text.Trim();
            if (title.Length == 0)
            {
                ShowToast("Bitte gib einen Titel für das Projekt ein.");
                titleBox.Focus();
                return;
            }
            if (!int.TryParse(progressBox.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var progress) ||
                progress is < 0 or > 100)
            {
                ShowToast("Bitte gib den Fortschritt als Zahl zwischen 0 und 100 ein.");
                progressBox.Focus();
                return;
            }

            var chosenStatus = statusRadios.FirstOrDefault(r => r.IsChecked == true)?.Content?.ToString() ?? "In Arbeit";
            var updated = new ProjectItem(
                existing?.Id ?? Guid.NewGuid(),
                title,
                ideaBox.Text.Trim(),
                chosenStatus,
                progress,
                nextStepBox.Text.Trim().Length == 0 ? "Ersten Schritt festlegen" : nextStepBox.Text.Trim(),
                horizonBox.Text.Trim().Length == 0 ? "Diese Woche" : horizonBox.Text.Trim());

            if (existing is not null)
            {
                var index = -1;
                for (var i = 0; i < LocalData.Projects.Count; i++)
                {
                    if (LocalData.Projects[i].Id != existing.Id) continue;
                    index = i;
                    break;
                }
                if (index >= 0) LocalData.Projects[index] = updated;
                else LocalData.Projects.Insert(0, updated);
            }
            else
            {
                LocalData.Projects.Insert(0, updated);
            }

            var saved = LocalStore.Save();
            CloseDialog();
            RefreshCurrentView();
            ShowToast(saved
                ? (existing is null ? "Projekt wurde gespeichert." : "Projekt wurde aktualisiert.")
                : "Das Projekt konnte nicht gespeichert werden. Bitte prüfe den Speicherplatz.");
        }));
        ShowDialog(existing is null ? "NEUES PROJEKT" : "PROJEKT BEARBEITEN",
            existing is null ? "Eine Idee bekommt Richtung" : "Projekt anpassen",
            body, "Wird automatisch lokal gespeichert", buttons);
    }

    private void DeleteProject(ProjectItem existing)
    {
        var item = LocalData.Projects.FirstOrDefault(p => p.Id == existing.Id);
        if (item is not null) LocalData.Projects.Remove(item);
        var saved = LocalStore.Save();
        CloseDialog();
        RefreshCurrentView();
        ShowToast(saved ? "Projekt wurde gelöscht." : "Das Projekt konnte nicht gelöscht werden.");
    }

    private static bool TryParseDate(string text, out DateTime date)
        => DateTime.TryParseExact(
            text.Trim(),
            new[] { "dd.MM.yyyy", "d.M.yyyy", "yyyy-MM-dd" },
            GermanFormat.Culture,
            DateTimeStyles.None,
            out date);

    private static bool TryParseTime(string text, out TimeSpan time)
    {
        if (DateTime.TryParseExact(
                text.Trim(),
                new[] { "H:mm", "HH:mm" },
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var parsed))
        {
            time = parsed.TimeOfDay;
            return true;
        }
        time = default;
        return false;
    }

    private void RefreshCurrentView()
    {
        UpdateSidebarCounts();
        if (_currentView is TodayView today) today.RefreshData();
        else if (_currentView is CalendarView calendar) calendar.RefreshData();
        else if (_currentView is TasksView tasks) tasks.Refresh();
        else if (_currentView is FilesView files) files.Reload();
        else if (_currentView is NotesView notes) notes.Refresh();
        else if (_currentView is ProjectsView projects) projects.Refresh();
        _settingsView?.RefreshDataSummary();
    }

    public void OpenDeleteTaskDialog(TaskItem task)
    {
        if (_dialogOpen) return;
        var body = new StackPanel();
        body.Children.Add(new TextBlock
        {
            Text = $"Möchtest du „{task.Title}“ wirklich löschen? Die Aufgabe wird dauerhaft von diesem Gerät entfernt.",
            Style = (Style)FindResource("BodyTextStyle"),
            Margin = new Thickness(0, 0, 0, 4)
        });
        var buttons = new List<Button>
        {
            DialogButton("Abbrechen", false, CloseDialog),
            DialogButton("Aufgabe löschen", true, () =>
            {
                var item = LocalData.Tasks.FirstOrDefault(t => t.Id == task.Id);
                if (item is not null) LocalData.Tasks.Remove(item);
                var saved = LocalStore.Save();
                CloseDialog();
                RefreshCurrentView();
                ShowToast(saved ? "Aufgabe wurde gelöscht." : "Die Aufgabe konnte nicht gelöscht werden.");
            }, "IcoTrash")
        };
        ShowDialog("AUFGABE LÖSCHEN", "Diese Aufgabe entfernen?", body,
            "Wird automatisch lokal gespeichert", buttons);
    }

    public void OpenResetDialog()
    {
        if (_dialogOpen) return;
        var body = new StackPanel();
        body.Children.Add(new TextBlock
        {
            Text = "Alle Notizen, Termine, Aufgaben, Projekte, Dateien, Ordner und Einstellungen werden dauerhaft von diesem Gerät gelöscht. Danach beginnst du wieder mit der Willkommensführung.",
            Style = (Style)FindResource("BodyTextStyle"),
            Margin = new Thickness(0, 0, 0, 14)
        });
        var notice = new Border { CornerRadius = new CornerRadius(14), Padding = new Thickness(12, 11, 12, 11) };
        notice.SetResourceReference(Border.BackgroundProperty, "ChipBgBrush");
        notice.Child = new TextBlock
        {
            Text = "Dieser Schritt lässt sich nicht rückgängig machen. Der Updater-Verlauf bleibt erhalten.",
            Style = (Style)FindResource("SmallTextStyle"),
            TextWrapping = TextWrapping.Wrap
        };
        body.Children.Add(notice);
        var buttons = new List<Button>
        {
            DialogButton("Abbrechen", false, CloseDialog),
            DialogButton("Alles zurücksetzen", true, () =>
            {
                CloseDialog();
                ResetAllData();
            }, "IcoTrash")
        };
        ShowDialog("DATEN ZURÜCKSETZEN", "Wirklich neu anfangen?", body,
            "Daten bleiben bis zur Bestätigung erhalten", buttons);
    }

    private void ResetAllData()
    {
        DetachTaskHandlers();
        LocalStore.ResetAll();
        ThemeManager.Apply(KlarPrototype.ThemeMode.Dark);
        _settingsView = null;
        _inSettings = false;
        _currentView = null;
        ViewHost.Content = null;
        BuildFolderEntries();
        UpdateSidebarCounts();
        ShowOnboarding();
    }

    public void ShowNoticeDialog(string title, string message)
    {
        if (_dialogOpen) return;
        var body = new StackPanel();
        body.Children.Add(new TextBlock
        {
            Text = message,
            Style = (Style)FindResource("BodyTextStyle")
        });
        var buttons = new List<Button> { DialogButton("Verstanden", true, CloseDialog) };
        ShowDialog("HINWEIS", title, body, "Klar · lokal auf diesem Gerät", buttons);
    }

    private void ShowNoticeDialog(string eyebrow, string title, string message)
    {
        if (_dialogOpen) return;
        var body = new StackPanel();
        body.Children.Add(new TextBlock
        {
            Text = message,
            Style = (Style)FindResource("BodyTextStyle"),
            TextWrapping = TextWrapping.Wrap
        });
        var buttons = new List<Button> { DialogButton("Verstanden", true, CloseDialog) };
        ShowDialog(eyebrow, title, body, "Klar · lokal auf diesem Gerät", buttons);
    }

    private TextBox NewTextBox(string text, bool multiline = false, double height = 0)
    {
        var box = new TextBox
        {
            Text = text,
            Style = (Style)FindResource("InputTextBoxStyle"),
            FontSize = 13.5
        };
        if (multiline)
        {
            box.AcceptsReturn = true;
            box.TextWrapping = TextWrapping.Wrap;
            box.VerticalContentAlignment = VerticalAlignment.Top;
            box.Height = height > 0 ? height : 110;
            box.Padding = new Thickness(12, 10, 12, 10);
            box.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        }
        return box;
    }

    private FrameworkElement Field(string label, TextBox box, double bottomMargin)
    {
        var panel = new StackPanel { Margin = new Thickness(0, 0, 0, bottomMargin) };
        panel.Children.Add(new TextBlock
        {
            Text = label,
            Style = (Style)FindResource("LabelTextStyle"),
            FontSize = 10.5
        });
        AutomationProperties.SetName(box, GermanFormat.Capitalize(label.ToLower(GermanFormat.Culture)));
        panel.Children.Add(box);
        return panel;
    }

    private FrameworkElement CreateToggleRow(string label, bool isChecked, out ToggleSwitch toggle)
    {
        var grid = new Grid { Margin = new Thickness(0, 1, 0, 8) };
        var text = new TextBlock
        {
            Text = label, Style = (Style)FindResource("BodyTextStyle"),
            VerticalAlignment = VerticalAlignment.Center
        };
        toggle = new ToggleSwitch
        {
            IsChecked = isChecked, HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center
        };
        AutomationProperties.SetName(toggle, label);
        grid.Children.Add(text);
        grid.Children.Add(toggle);
        return grid;
    }

    private FrameworkElement CreateStatusRow(string selected, List<RadioButton>? radios = null)
    {
        var wrapper = new StackPanel { Margin = new Thickness(0, 0, 0, 2) };
        wrapper.Children.Add(new TextBlock
        {
            Text = "STATUS", Style = (Style)FindResource("LabelTextStyle"), FontSize = 10.5
        });
        var holder = new Border { CornerRadius = new CornerRadius(15), Padding = new Thickness(4), HorizontalAlignment = HorizontalAlignment.Left };
        holder.SetResourceReference(Border.BackgroundProperty, "InputBgBrush");
        var stack = new StackPanel { Orientation = Orientation.Horizontal };
        var groupName = $"ProjectStatus{_dialogVersion}";
        foreach (var status in new[] { "In Arbeit", "Geplant", "Pausiert" })
        {
            var radio = new RadioButton
            {
                Content = status, GroupName = groupName,
                Style = (Style)FindResource("SegmentRadioStyle"),
                IsChecked = status == selected
            };
            radios?.Add(radio);
            stack.Children.Add(radio);
        }
        holder.Child = stack;
        wrapper.Children.Add(holder);
        return wrapper;
    }

    private Button DialogButton(string label, bool primary, Action onClick, string? iconKey = null)
    {
        var button = new Button
        {
            Style = (Style)FindResource(primary ? "PrimaryButtonStyle" : "SecondaryButtonStyle"),
            Height = 42, Margin = new Thickness(8, 0, 0, 0),
            Padding = new Thickness(15, 0, 15, 0),
            FontSize = 12.5
        };
        if (iconKey is null)
        {
            button.Content = label;
        }
        else
        {
            var content = new StackPanel { Orientation = Orientation.Horizontal };
            var icon = new IconView
            {
                Data = (Geometry)FindResource(iconKey), Width = 16, Height = 16,
                VerticalAlignment = VerticalAlignment.Center
            };
            icon.SetResourceReference(Control.ForegroundProperty, primary ? "OnAccentBrush" : "TextSecondaryBrush");
            content.Children.Add(icon);
            content.Children.Add(new TextBlock
            {
                Text = label, Margin = new Thickness(7, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            });
            button.Content = content;
        }
        AutomationProperties.SetName(button, label);
        button.Click += (_, _) => onClick();
        return button;
    }

    private void ShowDialog(string eyebrow, string title, FrameworkElement body, string hint, IEnumerable<Button> buttons,
        bool dismissable = true)
    {
        CloseSearch(true);
        _dialogVersion++;
        _dialogOpen = true;
        _dialogDismissable = dismissable;
        DialogCloseButton.Visibility = dismissable ? Visibility.Visible : Visibility.Collapsed;
        DialogEyebrow.Text = eyebrow;
        DialogTitle.Text = title;
        DialogTitle.Visibility = string.IsNullOrWhiteSpace(title) ? Visibility.Collapsed : Visibility.Visible;
        DialogHintText.Text = hint;
        DialogBody.Children.Clear();
        DialogBody.Children.Add(body);
        DialogButtons.Children.Clear();
        foreach (var button in buttons) DialogButtons.Children.Add(button);

        DialogLayer.Visibility = Visibility.Visible;
        DialogScrim.Opacity = 0;
        DialogCard.Opacity = 0;
        DialogScale.ScaleX = 1;
        DialogScale.ScaleY = 1;
        DialogTranslate.Y = 0;

        if (AppState.AnimationsEnabled)
        {
            AnimateOpacityNow(DialogScrim, 0.62, 260);
            AnimateOpacityNow(DialogCard, 1, 230);
            DialogScale.BeginAnimation(ScaleTransform.ScaleXProperty,
                new DoubleAnimation(0.955, 1, TimeSpan.FromMilliseconds(290))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
                    FillBehavior = FillBehavior.Stop
                });
            DialogScale.BeginAnimation(ScaleTransform.ScaleYProperty,
                new DoubleAnimation(0.955, 1, TimeSpan.FromMilliseconds(290))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
                    FillBehavior = FillBehavior.Stop
                });
            DialogTranslate.BeginAnimation(TranslateTransform.YProperty,
                new DoubleAnimation(16, 0, TimeSpan.FromMilliseconds(320))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
                    FillBehavior = FillBehavior.Stop
                });
        }
        else
        {
            DialogScrim.Opacity = 0.62;
            DialogCard.Opacity = 1;
        }

        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
        {
            var firstBox = Motion.FindVisualChildren<TextBox>(DialogBody).FirstOrDefault();
            if (firstBox is not null)
            {
                firstBox.Focus();
                firstBox.SelectAll();
            }
        }));
    }

    private async void CloseDialog()
    {
        await CloseDialogInternal(force: false);
    }

    private async void ForceCloseDialog()
    {
        await CloseDialogInternal(force: true);
    }

    private async Task CloseDialogInternal(bool force)
    {
        if (!_dialogOpen || (!_dialogDismissable && !force)) return;
        _dialogOpen = false;
        var version = _dialogVersion;
        if (AppState.AnimationsEnabled)
        {
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            AnimateOpacityNow(DialogScrim, 0, 160);
            var fade = AnimateOpacityToAsync(DialogCard, 0, 170);

            var oldScaleX = DialogScale.ScaleX;
            var oldScaleY = DialogScale.ScaleY;
            DialogScale.BeginAnimation(ScaleTransform.ScaleXProperty,
                new DoubleAnimation(oldScaleX, 0.972, TimeSpan.FromMilliseconds(160))
                {
                    EasingFunction = ease, FillBehavior = FillBehavior.Stop
                });
            DialogScale.BeginAnimation(ScaleTransform.ScaleYProperty,
                new DoubleAnimation(oldScaleY, 0.972, TimeSpan.FromMilliseconds(160))
                {
                    EasingFunction = ease, FillBehavior = FillBehavior.Stop
                });

            var oldY = DialogTranslate.Y;
            DialogTranslate.BeginAnimation(TranslateTransform.YProperty, null);
            DialogTranslate.Y = 10;
            DialogTranslate.BeginAnimation(TranslateTransform.YProperty,
                new DoubleAnimation(oldY, 10, TimeSpan.FromMilliseconds(160))
                {
                    EasingFunction = ease, FillBehavior = FillBehavior.Stop
                });

            // Auf das tatsächliche Ende des langsamsten Teilübergangs warten,
            // statt das Fenster nach einer festen Zeitspanne halbfertig zu schließen.
            await Task.WhenAny(fade, Task.Delay(300));
            if (version != _dialogVersion) return;
        }
        else
        {
            DialogScrim.Opacity = 0;
            DialogCard.Opacity = 0;
        }
        DialogLayer.Visibility = Visibility.Collapsed;
        DialogBody.Children.Clear();
        DialogButtons.Children.Clear();
        _dialogDismissable = true;
        DialogCloseButton.Visibility = Visibility.Visible;
    }

    private void DialogScrim_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) => CloseDialog();
    private void DialogClose_Click(object sender, RoutedEventArgs e) => CloseDialog();

    // ==================================================================
    //  Auto-Updater: GitHub-Release prüfen, Installer laden und starten
    // ==================================================================

    private async Task RunStartupUpdateCheckAsync()
    {
        try
        {
            await Task.Delay(1800, _lifetimeCts.Token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (_dialogOpen || _updateCheckInProgress || _updateDownloadInProgress) return;
        await CheckForUpdatesAsync(manual: false);
    }

    /// <summary>Wird vom Button in den Einstellungen aufgerufen.</summary>
    public async void CheckForUpdatesManually()
    {
        await CheckForUpdatesAsync(manual: true);
    }

    private async Task CheckForUpdatesAsync(bool manual)
    {
        if (_updateCheckInProgress || _updateDownloadInProgress) return;
        _updateCheckInProgress = true;
        if (manual) _settingsView?.SetUpdateBusy(true);

        try
        {
            var updater = new GitHubUpdater();
            var currentVersion = GitHubUpdater.GetCurrentVersion();
            var result = await updater.CheckForUpdatesAsync(currentVersion, _lifetimeCts.Token);

            if (result.IsUpdateAvailable && result.Update is { } info)
            {
                SetUpdateStatus($"Neue Version {info.Version} verfügbar (installiert: {info.CurrentVersion}).");
                if (!_dialogOpen) ShowUpdateAvailableDialog(info);
                return;
            }

            var currentText = GitHubUpdater.FormatVersion(result.CurrentVersion);
            SetUpdateStatus($"Du bist auf dem neuesten Stand (Version {currentText}).");
            if (manual)
            {
                ShowUpdateNoticeDialog("UPDATE-PRÜFUNG", "Klar ist aktuell",
                    $"Du nutzt bereits Version {currentText} – derzeit ist keine neuere Version verfügbar.");
            }
        }
        catch (OperationCanceledException)
        {
            // Fenster wurde während der Prüfung geschlossen.
        }
        catch (Exception ex)
        {
            var message = ex is UpdaterException
                ? ex.Message
                : "Die Update-Prüfung konnte nicht abgeschlossen werden.";
            SetUpdateStatus("Update-Prüfung derzeit nicht möglich.");
            if (manual)
            {
                ShowUpdateNoticeDialog("UPDATE-PRÜFUNG", "Prüfung nicht möglich",
                    $"{message}\n\nBitte prüfe deine Internetverbindung und versuche es später erneut.");
            }
        }
        finally
        {
            _updateCheckInProgress = false;
            _settingsView?.SetUpdateBusy(false);
        }
    }

    private void SetUpdateStatus(string text)
    {
        _updateStatus = text;
        _settingsView?.SetUpdateStatus(text);
    }

    private void ShowUpdateAvailableDialog(UpdateInfo info)
    {
        var body = new StackPanel();
        body.Children.Add(new TextBlock
        {
            Text = $"Installierte Version {info.CurrentVersion}  →  verfügbare Version {info.Version}",
            Style = (Style)FindResource("MetaTextStyle"),
            Margin = new Thickness(0, 0, 0, 12),
            TextWrapping = TextWrapping.Wrap
        });

        var notesBlock = CreateReleaseNotesBlock(info.ReleaseNotes);
        if (notesBlock is not null) body.Children.Add(notesBlock);

        body.Children.Add(new TextBlock
        {
            Text = "Mit „Jetzt aktualisieren“ wird der Installer von GitHub geladen, per SHA-256 geprüft und installiert. Klar wird dafür kurz geschlossen und danach neu gestartet. Deine lokalen Dateien bleiben erhalten.",
            Style = (Style)FindResource("BodyTextStyle"),
            Margin = new Thickness(0, 14, 0, 0)
        });

        var buttons = new List<Button>
        {
            DialogButton("Später", false, CloseDialog),
            DialogButton("Jetzt aktualisieren", true, () => _ = DownloadAndInstallUpdateAsync(info), "IcoDownload")
        };

        ShowDialog("UPDATE VERFÜGBAR", $"Klar {info.Version} ist verfügbar", body,
            "Unsigned Build · Prüfsumme wird verifiziert", buttons);
    }

    private void ShowUpdateNoticeDialog(string eyebrow, string title, string message)
    {
        var body = new StackPanel();
        body.Children.Add(new TextBlock
        {
            Text = message,
            Style = (Style)FindResource("BodyTextStyle"),
            TextWrapping = TextWrapping.Wrap
        });
        var buttons = new List<Button> { DialogButton("Schließen", true, CloseDialog) };
        ShowDialog(eyebrow, title, body, "Klar · Update", buttons);
    }

    private Border? CreateReleaseNotesBlock(string notes)
    {
        var readable = MakeReadableReleaseNotes(notes);
        if (readable is null) return null;

        var block = new Border
        {
            CornerRadius = new CornerRadius(16),
            Padding = new Thickness(14, 12, 14, 12)
        };
        block.SetResourceReference(Border.BackgroundProperty, "SurfaceBrush");
        block.Child = new TextBlock
        {
            Text = readable,
            Style = (Style)FindResource("BodyTextStyle"),
            TextWrapping = TextWrapping.Wrap,
            LineHeight = 19
        };
        return block;
    }

    private static string? MakeReadableReleaseNotes(string notes)
    {
        if (string.IsNullOrWhiteSpace(notes)) return null;

        var output = new List<string>();
        foreach (var rawLine in notes.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
        {
            var line = rawLine.Trim();
            if (line.StartsWith("```", StringComparison.Ordinal)) continue;
            if (line.Length == 0)
            {
                if (output.Count > 0 && output[^1].Length > 0) output.Add(string.Empty);
                continue;
            }

            line = Regex.Replace(line, @"^[-*]\s+", "• ");
            line = line.Replace("**", string.Empty).Replace("__", string.Empty).Replace("`", string.Empty);
            line = Regex.Replace(line, @"\[(.+?)\]\((https?://[^)]+)\)", "$1: $2");
            output.Add(line);
        }

        var text = string.Join("\n", output).Trim();
        if (text.Length == 0) return null;
        if (text.Length > 1200) text = text[..1200].TrimEnd() + " …";
        return text;
    }

    private async Task DownloadAndInstallUpdateAsync(UpdateInfo info)
    {
        if (_updateDownloadInProgress) return;
        _updateDownloadInProgress = true;

        try
        {
            var body = new StackPanel();
            var statusText = new TextBlock
            {
                Text = "Verbindung zu GitHub …",
                Style = (Style)FindResource("BodyTextStyle")
            };
            var progressBar = new ProgressBar
            {
                Style = (Style)FindResource("AccentProgressStyle"),
                Height = 9,
                Minimum = 0,
                Maximum = 100,
                Value = 0,
                Margin = new Thickness(0, 14, 0, 10)
            };
            var detailText = new TextBlock
            {
                Text = info.InstallerFileName,
                Style = (Style)FindResource("SmallTextStyle")
            };
            body.Children.Add(statusText);
            body.Children.Add(progressBar);
            body.Children.Add(detailText);

            ShowDialog("UPDATE", $"Klar {info.Version} wird geladen", body,
                "Bitte das Fenster geöffnet lassen.", Array.Empty<Button>(), dismissable: false);
            SetUpdateStatus($"Update {info.Version} wird heruntergeladen …");

            var progress = new Progress<UpdateDownloadProgress>(p =>
            {
                if (p.TotalBytes is > 0)
                {
                    var percent = Math.Clamp(p.BytesReceived * 100.0 / p.TotalBytes.Value, 0, 100);
                    progressBar.IsIndeterminate = false;
                    progressBar.Value = percent;
                    statusText.Text = $"Update wird heruntergeladen … {percent:0} %";
                    detailText.Text = $"{FormatMegabytes(p.BytesReceived)} von {FormatMegabytes(p.TotalBytes.Value)}";
                }
                else
                {
                    progressBar.IsIndeterminate = true;
                    statusText.Text = $"Update wird heruntergeladen … {FormatMegabytes(p.BytesReceived)}";
                }
            });

            var updater = new GitHubUpdater();
            var installerPath = await updater.DownloadInstallerAsync(info, progress, _lifetimeCts.Token);

            progressBar.IsIndeterminate = false;
            progressBar.Value = 100;
            statusText.Text = "Prüfsumme gültig. Klar wird jetzt aktualisiert …";
            detailText.Text = "Die App wird kurz geschlossen und nach der Installation neu gestartet.";
            SetUpdateStatus($"Update {info.Version} wird installiert …");
            await Task.Delay(550, _lifetimeCts.Token);

            GitHubUpdater.LaunchInstaller(installerPath);
            Application.Current.Shutdown();
        }
        catch (OperationCanceledException)
        {
            // Fenster wurde während des Downloads geschlossen.
        }
        catch (Exception ex)
        {
            var message = ex is UpdaterException
                ? ex.Message
                : "Das Update konnte nicht heruntergeladen oder installiert werden.";
            SetUpdateStatus("Update fehlgeschlagen – die installierte Version bleibt unverändert.");
            ForceCloseDialog();
            ShowUpdateNoticeDialog("UPDATE-FEHLER", "Update nicht abgeschlossen",
                $"{message}\n\nDie installierte Version bleibt unverändert. Du kannst es später erneut versuchen.");
        }
        finally
        {
            _updateDownloadInProgress = false;
        }
    }

    private static string FormatMegabytes(long bytes) => $"{bytes / (1024.0 * 1024.0):0.0} MB";

    // ==================================================================
    //  Toast
    // ==================================================================

    public async void ShowToast(string message)
    {
        _toastCts?.Cancel();
        var cts = new CancellationTokenSource();
        _toastCts = cts;
        ToastText.Text = message;
        var wasVisible = Toast.Visibility == Visibility.Visible;
        var fromOpacity = wasVisible ? Toast.Opacity : 0;
        var fromY = ToastTranslate.Y;
        Toast.Visibility = Visibility.Visible;
        Toast.BeginAnimation(OpacityProperty, null);
        Toast.Opacity = fromOpacity;
        ToastTranslate.BeginAnimation(TranslateTransform.YProperty, null);
        ToastTranslate.Y = 0;
        if (AppState.AnimationsEnabled)
        {
            AnimateOpacityNow(Toast, 1, 200);
            var startY = wasVisible ? fromY : 10;
            if (Math.Abs(startY) > 0.01)
            {
                ToastTranslate.BeginAnimation(TranslateTransform.YProperty,
                    new DoubleAnimation(startY, 0, TimeSpan.FromMilliseconds(240))
                    {
                        EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
                        FillBehavior = FillBehavior.Stop
                    });
            }
        }
        else
        {
            Toast.Opacity = 1;
        }
        try { await Task.Delay(3100, cts.Token); } catch { return; }
        if (cts.IsCancellationRequested) return;
        if (AppState.AnimationsEnabled)
        {
            AnimateOpacityNow(Toast, 0, 180);
            ToastTranslate.BeginAnimation(TranslateTransform.YProperty, null);
            ToastTranslate.Y = 0;
            var hideY = 6;
            ToastTranslate.BeginAnimation(TranslateTransform.YProperty,
                new DoubleAnimation(0, hideY, TimeSpan.FromMilliseconds(190))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn },
                    FillBehavior = FillBehavior.HoldEnd
                });
            try { await Task.Delay(200, cts.Token); } catch { return; }
        }
        if (!cts.IsCancellationRequested)
        {
            Toast.Visibility = Visibility.Collapsed;
            Toast.Opacity = 0;
        }
    }

    // ==================================================================
    //  Kleine Animations-Helfer
    // ==================================================================

    private static DoubleAnimation MakeAnimation(double from, double to, double milliseconds, IEasingFunction? ease = null)
        => new(from, to, TimeSpan.FromMilliseconds(milliseconds))
        {
            EasingFunction = ease,
            FillBehavior = FillBehavior.Stop
        };

    private void AnimateOpacityNow(FrameworkElement element, double target, double milliseconds)
    {
        _ = AnimateOpacityToAsync(element, target, milliseconds);
    }

    private Task AnimateOpacityToAsync(FrameworkElement element, double target, double milliseconds)
    {
        // Vor dem Entfernen der alten Animation abtasten: So beginnt auch ein
        // schnell unterbrochener Übergang exakt beim sichtbaren Zwischenwert.
        var from = element.Opacity;
        element.BeginAnimation(OpacityProperty, null);
        if (!AppState.AnimationsEnabled || Math.Abs(from - target) < 0.001)
        {
            element.Opacity = target;
            return Task.CompletedTask;
        }

        var completion = new TaskCompletionSource();
        var animation = MakeAnimation(from, target, milliseconds,
            new CubicEase { EasingMode = EasingMode.EaseOut });
        animation.Completed += (_, _) => completion.TrySetResult();
        element.Opacity = target;
        element.BeginAnimation(OpacityProperty, animation);
        return completion.Task;
    }

    // ==================================================================
    //  Fenster, Tastatur, Tastenkürzel
    // ==================================================================

    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void Maximize_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void Window_StateChanged(object? sender, EventArgs e)
    {
        if (MaximizeButton is null) return;
        var maximized = WindowState == WindowState.Maximized;
        MaximizeIcon.Visibility = maximized ? Visibility.Collapsed : Visibility.Visible;
        RestoreIcon.Visibility = maximized ? Visibility.Visible : Visibility.Collapsed;
        var action = maximized ? "Wiederherstellen" : "Maximieren";
        MaximizeButton.ToolTip = action;
        AutomationProperties.SetName(MaximizeButton, action);
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (_onboardingActive)
        {
            if (e.Key == Key.Escape) e.Handled = true;
            return;
        }
        if (e.Key == Key.Escape)
        {
            if (_dialogOpen)
            {
                if (_dialogDismissable) CloseDialog();
                e.Handled = true;
                return;
            }
            if (SearchResultsCard.Visibility == Visibility.Visible || TopSearchBox.Text.Length > 0)
            {
                CloseSearch(true);
                Keyboard.ClearFocus();
                e.Handled = true;
                return;
            }
            if (_inSettings)
            {
                LeaveSettings();
                e.Handled = true;
                return;
            }
        }

        if (_dialogOpen) return;
        var modifiers = Keyboard.Modifiers;

        if (modifiers == ModifierKeys.Control && e.Key == Key.F)
        {
            FocusTopSearch();
            e.Handled = true;
            return;
        }
        if (modifiers == (ModifierKeys.Control | ModifierKeys.Shift) && e.Key == Key.L)
        {
            ThemeManager.Toggle();
            AppState.IsDark = ThemeManager.Current == KlarPrototype.ThemeMode.Dark;
            LocalStore.Save();
            _settingsView?.SyncFromAppState();
            e.Handled = true;
            return;
        }
        if (modifiers == ModifierKeys.Control)
        {
            DemoView? view = e.Key switch
            {
                Key.D1 => DemoView.Today,
                Key.D2 => DemoView.Calendar,
                Key.D3 => DemoView.Notes,
                Key.D4 => DemoView.Tasks,
                Key.D5 => DemoView.Projects,
                _ => null
            };
            if (view is not null)
            {
                Navigate(view.Value);
                e.Handled = true;
            }
        }
    }

    // ==================================================================
    //  Baum-Helfer
    // ==================================================================

    private static bool IsWithin(DependencyObject? source, DependencyObject ancestor)
    {
        var current = source;
        while (current is not null)
        {
            if (ReferenceEquals(current, ancestor)) return true;
            current = current is Visual ? VisualTreeHelper.GetParent(current) : LogicalTreeHelper.GetParent(current);
        }
        return false;
    }
}
