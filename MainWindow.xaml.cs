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
    private const double ExpandedSidebarWidth = 292;
    private const double CollapsedSidebarWidth = 78;
    private const double SettingsSidebarWidth = 244;
    private const double ExpandDuration = 430;
    private const double IndicatorStep = 52;
    private const double InlineSearchOpenHeight = 52;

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

    private readonly List<NavEntry> _navEntries = new();
    private readonly List<FolderEntry> _folderEntries = new();
    private bool _windowLoaded;
    private bool _sidebarCollapsed;
    private bool _inSettings;
    private bool _searchOpen;
    private bool _searchIsFlyout;
    private bool _suppressSearchChange;
    private bool _dialogOpen;
    private bool _dialogDismissable = true;
    private int _dialogVersion;
    private DemoView _returnView = DemoView.Today;
    private UserControl? _currentView;
    private SettingsView? _settingsView;
    private CancellationTokenSource? _sidebarCts;
    private CancellationTokenSource? _searchCts;
    private CancellationTokenSource? _settingsCts;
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
            new NavEntry { View = DemoView.Projects, Button = NavProjects, Icon = NavProjectsIcon, Label = NavProjectsLabel, CounterHost = NavProjectsCount.Parent as FrameworkElement }
        });

        BuildFolderEntries();
        SettingsSidebar.CategoryChanged += SettingsSidebar_CategoryChanged;
        SettingsSidebar.BackRequested += SettingsSidebar_BackRequested;
        Loaded += MainWindow_Loaded;
        LocalData.Tasks.CollectionChanged += Tasks_CollectionChanged;
        AttachTaskHandlers();
        LocalStore.SaveFailed += LocalStore_SaveFailed;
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
        _lifetimeCts.Cancel();
        _lifetimeCts.Dispose();
        _hwndSource?.RemoveHook(WndProc);
        base.OnClosed(e);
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
                new OnboardingFeature("IcoPlus", "Neu anlegen", "Mit dem orangefarbenen Plus oben rechts erstellst du Termine, Notizen, Aufgaben und Projekte."),
                new OnboardingFeature("IcoEdit", "Öffnen & bearbeiten", "Klicke auf eine Karte, um sie zu bearbeiten. Aufgaben hakst du direkt in der Liste ab."),
                new OnboardingFeature("IcoSearch", "Alles durchsuchen", "Über die Lupe findest du Termine, Notizen, Aufgaben, Projekte und Dateien."),
                new OnboardingFeature("IcoGear", "Einstellungen", "Unten links stellst du Darstellung, Kalender, Daten und Updates ein.")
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
                new OnboardingFeature("IcoSparkles", "Tipp", "Mit „Eintrag“ oben rechts beginnst du mit einem Termin. Alles andere findest du in der linken Leiste.")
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
            Dispatcher.BeginInvoke(DispatcherPriority.DataBind, new Action(UpdateSidebarCounts));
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
    }

    public void RefreshWorkspaceBrand()
    {
        BrandSubtitle.Text = string.IsNullOrWhiteSpace(AppState.WorkspaceName)
            ? "Dein persönlicher Raum"
            : AppState.WorkspaceName;
    }

    // ==================================================================
    //  Sidebar: Ordner, Navigation, aktive Zustände
    // ==================================================================

    private void BuildFolderEntries()
    {
        FolderList.Children.Clear();
        _folderEntries.Clear();
        var folderIcon = (Geometry)FindResource("IcoFolder");
        var chevron = (Geometry)FindResource("IcoChevronRight");
        var textFont = (FontFamily)FindResource("TextFont");
        var style = (Style)FindResource("FolderButtonStyle");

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
        var index = -1;
        for (var i = 0; i < _navEntries.Count; i++)
        {
            var active = !isFiles && _navEntries[i].View == view;
            SetNavEntryActive(_navEntries[i], active);
            if (active) index = i;
        }
        SetFolderEntriesState(isFiles);

        if (isFiles || index < 0)
        {
            AnimateIndicatorY(NavIndicatorTransform.Y, animateIndicator);
            AnimateIndicatorOpacity(0, animateIndicator);
        }
        else
        {
            AnimateIndicatorY(index * IndicatorStep, animateIndicator);
            AnimateIndicatorOpacity(1, false);
        }
    }

    private void AnimateIndicatorY(double target, bool animate)
    {
        if (!animate || !AppState.AnimationsEnabled)
        {
            NavIndicatorTransform.BeginAnimation(TranslateTransform.YProperty, null);
            NavIndicatorTransform.Y = target;
            return;
        }
        var from = NavIndicatorTransform.Y;
        if (Math.Abs(from - target) < 0.5) return;
        NavIndicatorTransform.Y = target;
        NavIndicatorTransform.BeginAnimation(TranslateTransform.YProperty,
            new DoubleAnimation(from, target, TimeSpan.FromMilliseconds(320))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
                FillBehavior = FillBehavior.Stop
            });
    }

    private void AnimateIndicatorOpacity(double target, bool animate)
    {
        if (!animate || !AppState.AnimationsEnabled)
        {
            NavIndicator.BeginAnimation(OpacityProperty, null);
            NavIndicator.Opacity = target;
            return;
        }
        var from = NavIndicator.Opacity;
        if (Math.Abs(from - target) < 0.01) return;
        AnimateOpacityNow(NavIndicator, target, 180);
    }

    private void Nav_Click(object sender, RoutedEventArgs e)
    {
        if (_inSettings) return;
        if (sender is Button { Tag: string tag } && Enum.TryParse<DemoView>(tag, out var view))
            Navigate(view);
    }

    private void Folder_Click(object sender, RoutedEventArgs e)
    {
        if (_inSettings) return;
        if (sender is Button { Tag: string folder })
            Navigate(DemoView.Files, folder);
    }

    private void AddFolder_Click(object sender, RoutedEventArgs e) => OpenAddFolderDialog();

    private void OpenAddFolderDialog()
    {
        if (_dialogOpen) return;
        var nameBox = NewTextBox(string.Empty);
        var body = new StackPanel();
        body.Children.Add(Field("NAME DES ORDNERS", nameBox, 10));
        body.Children.Add(new TextBlock
        {
            Text = "Der Ordner wird in der linken Seitenleiste angezeigt. Seine Dateien bleiben ausschließlich auf diesem Gerät.",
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
            ShowToast("Lege zuerst über das Plus neben „Dateien“ einen Ordner an.");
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
        if (_inSettings) return;
        if (view == DemoView.Settings)
        {
            OpenSettings();
            return;
        }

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
        UpdateNavSelection(view, animateIndicator);
        if (animate)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded,
                new Action(() => PlayReveal(_currentView)));
        }
    }

    /// <summary>Staggered entrance for every element marked with Motion.Reveal inside root.</summary>
    public void PlayReveal(DependencyObject root)
    {
        if (!AppState.AnimationsEnabled) return;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() => PlayRevealCore(root)));
    }

    private void PlayRevealCore(DependencyObject root)
    {
        if (!AppState.AnimationsEnabled || !_windowLoaded) return;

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

            // Laufende Zahlen aus einer früheren Animation verwerfen, damit der
            // neue Durchgang immer von einem sauberen Ausgangswert startet.
            element.BeginAnimation(OpacityProperty, null);
            translate.BeginAnimation(TranslateTransform.YProperty, null);
            var baseOpacity = element.Opacity;
            var baseY = translate.Y;
            element.Opacity = baseOpacity;
            translate.Y = baseY;

            var delay = TimeSpan.FromMilliseconds(Math.Min(index * 52, 580));
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            var opacity = new DoubleAnimation(0, baseOpacity, TimeSpan.FromMilliseconds(390))
            {
                BeginTime = delay, EasingFunction = ease, FillBehavior = FillBehavior.Stop
            };
            var slide = new DoubleAnimation(baseY + 16, baseY, TimeSpan.FromMilliseconds(440))
            {
                BeginTime = delay, EasingFunction = ease, FillBehavior = FillBehavior.Stop
            };
            element.BeginAnimation(OpacityProperty, opacity);
            translate.BeginAnimation(TranslateTransform.YProperty, slide);
            index++;
        }
    }

    // ==================================================================
    //  Sidebar: Ein-/Ausklappen
    // ==================================================================

    private FrameworkElement[] GetSidebarFadeElements()
    {
        var list = new List<FrameworkElement> { BrandPanel };
        foreach (var entry in _navEntries)
        {
            list.Add(entry.Label);
            if (entry.CounterHost is not null) list.Add(entry.CounterHost);
        }
        list.Add(FilesSection);
        list.Add(StorageBadge);
        list.Add(SettingsLabel);
        return list.ToArray();
    }

    private void SidebarCollapseButton_Click(object sender, RoutedEventArgs e)
    {
        if (_inSettings) return;
        _ = SetSidebarCollapsedAsync(!_sidebarCollapsed);
    }

    private void UpdateCollapseButtonState()
    {
        CollapseIcon.Data = (Geometry)FindResource(_sidebarCollapsed ? "IcoChevronRight" : "IcoChevronLeft");
        SidebarCollapseButton.ToolTip = _sidebarCollapsed ? "Sidebar ausklappen" : "Sidebar minimieren";
        AutomationProperties.SetName(SidebarCollapseButton,
            _sidebarCollapsed ? "Sidebar ausklappen" : "Sidebar minimieren");
    }

    private async Task SetSidebarCollapsedAsync(bool collapse)
    {
        _sidebarCollapsed = collapse;
        UpdateCollapseButtonState();
        CloseSearch(true);
        _sidebarCts?.Cancel();
        var cts = new CancellationTokenSource();
        _sidebarCts = cts;
        var animate = AppState.AnimationsEnabled;
        var targetWidth = collapse ? CollapsedSidebarWidth : ExpandedSidebarWidth;

        if (!animate)
        {
            SidebarHost.Width = targetWidth;
            ApplySidebarAppearance(collapse, beforeReveal: false);
            return;
        }

        if (collapse)
        {
            foreach (var el in GetSidebarFadeElements())
                AnimateOpacityNow(el, 0, 155);
            AnimateSidebarWidth(targetWidth, ExpandDuration);
            try { await Task.Delay(165, cts.Token); } catch { return; }
            if (cts != _sidebarCts) return;
            ApplySidebarAppearance(true, beforeReveal: false);
        }
        else
        {
            ApplySidebarAppearance(false, beforeReveal: true);
            AnimateSidebarWidth(targetWidth, ExpandDuration);
            try { await Task.Delay(105, cts.Token); } catch { return; }
            if (cts != _sidebarCts) return;
            foreach (var el in GetSidebarFadeElements())
                AnimateOpacityNow(el, 1, 250);
        }
    }

    /// <summary>
    /// Setzt das kompakte oder breite Erscheinungsbild der Sidebar. Die Breite
    /// selbst wird separat animiert.
    /// </summary>
    private void ApplySidebarAppearance(bool compact, bool beforeReveal)
    {
        var fadeElements = GetSidebarFadeElements();
        foreach (var entry in _navEntries)
        {
            var grid = (Grid)entry.Button.Content;
            if (compact)
            {
                entry.Button.Padding = new Thickness(0);
                entry.Button.HorizontalContentAlignment = HorizontalAlignment.Center;
                grid.ColumnDefinitions[0].Width = new GridLength(20);
            }
            else
            {
                entry.Button.Padding = new Thickness(10, 0, 10, 0);
                entry.Button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                grid.ColumnDefinitions[0].Width = new GridLength(30);
            }
        }

        if (SettingsButton.Content is Grid settingsGrid)
        {
            SettingsButton.Padding = compact ? new Thickness(0) : new Thickness(10, 0, 10, 0);
            SettingsButton.HorizontalContentAlignment = compact ? HorizontalAlignment.Center : HorizontalAlignment.Stretch;
            settingsGrid.ColumnDefinitions[0].Width = new GridLength(compact ? 20 : 30);
        }

        var topButtonWidth = compact ? 28d : 34d;
        var topButtonHeight = compact ? 30d : 34d;
        SidebarSearchButton.Width = topButtonWidth;
        SidebarSearchButton.Height = topButtonHeight;
        SidebarCollapseButton.Width = topButtonWidth;
        SidebarCollapseButton.Height = topButtonHeight;

        foreach (var element in fadeElements)
        {
            element.BeginAnimation(OpacityProperty, null);
            if (compact)
            {
                element.Visibility = Visibility.Collapsed;
                element.Opacity = 1; // bereit für das nächste Ausklappen
            }
            else
            {
                element.Visibility = Visibility.Visible;
                element.Opacity = beforeReveal ? 0 : 1;
            }
        }

        if (compact)
        {
            InlineSearchPanel.Visibility = Visibility.Collapsed;
            InlineSearchPanel.Height = 0;
            InlineSearchPanel.Opacity = 0;
        }
    }

    private void AnimateSidebarWidth(double target, double milliseconds)
    {
        if (!AppState.AnimationsEnabled)
        {
            SidebarHost.BeginAnimation(WidthProperty, null);
            SidebarHost.Width = target;
            return;
        }
        var from = SidebarHost.ActualWidth > 1 ? SidebarHost.ActualWidth : SidebarHost.Width;
        SidebarHost.Width = target;
        if (Math.Abs(from - target) < 0.5) return;
        SidebarHost.BeginAnimation(WidthProperty,
            new DoubleAnimation(from, target, TimeSpan.FromMilliseconds(milliseconds))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut },
                FillBehavior = FillBehavior.Stop
            });
    }

    // ==================================================================
    //  Einstellungen: Kategorieleiste ein- und ausblenden
    // ==================================================================

    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        if (!_inSettings) OpenSettings();
    }

    private void ExitSettingsImmediately()
    {
        _settingsCts?.Cancel();
        _inSettings = false;
        SidebarHost.BeginAnimation(WidthProperty, null);
        _sidebarCollapsed = false;
        SidebarHost.Width = ExpandedSidebarWidth;
        MainSidebar.Visibility = Visibility.Visible;
        MainSidebar.Opacity = 1;
        SettingsSidebar.Visibility = Visibility.Collapsed;
        SettingsSidebar.Opacity = 0;
        UpdateCollapseButtonState();
        ApplySidebarAppearance(false, beforeReveal: false);
        foreach (var element in GetSidebarFadeElements()) element.Opacity = 1;
    }

    private async void OpenSettings()
    {
        if (_inSettings) return;
        _inSettings = true;
        _returnView = AppState.CurrentView is DemoView.Settings ? DemoView.Today : AppState.CurrentView;
        AppState.CurrentView = DemoView.Settings;
        CloseSearch(true);
        _sidebarCts?.Cancel();
        _settingsCts?.Cancel();
        var cts = new CancellationTokenSource();
        _settingsCts = cts;

        _settingsView ??= new SettingsView();
        _settingsView.SetUpdateStatus(_updateStatus);
        _settingsView.SetUpdateBusy(_updateCheckInProgress);
        _settingsView.ShowCategory(AppState.SettingsCategory, false);
        ViewHost.Content = _settingsView;
        SettingsSidebar.SetCategory(AppState.SettingsCategory, false);
        SettingsSidebar.Visibility = Visibility.Visible;
        SettingsSidebar.Opacity = 0;

        var animate = AppState.AnimationsEnabled;
        if (animate)
        {
            AnimateSidebarWidth(SettingsSidebarWidth, 380);
            AnimateOpacityNow(MainSidebar, 0, 170);
            AnimateOpacityNow(SettingsSidebar, 1, 270);
        }
        else
        {
            SidebarHost.Width = SettingsSidebarWidth;
            MainSidebar.Opacity = 0;
            SettingsSidebar.Opacity = 1;
        }

        _ = Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
        {
            if (cts == _settingsCts) PlayReveal(_settingsView);
        }));

        try { await Task.Delay(animate ? 260 : 1, cts.Token); } catch { return; }
        if (!_inSettings || cts != _settingsCts) return;
        MainSidebar.Visibility = Visibility.Collapsed;
        SettingsSidebar.Opacity = 1;
        SidebarHost.Width = SettingsSidebarWidth;
    }

    private void SettingsSidebar_CategoryChanged(object? sender, SettingsCategory category)
    {
        if (!_inSettings) return;
        _settingsView?.ShowCategory(category, true);
    }

    private void SettingsSidebar_BackRequested(object? sender, EventArgs e)
        => _ = CloseSettingsAsync();

    private async Task CloseSettingsAsync()
    {
        if (!_inSettings) return;
        _inSettings = false;
        _settingsCts?.Cancel();
        var cts = new CancellationTokenSource();
        _settingsCts = cts;
        var targetWidth = _sidebarCollapsed ? CollapsedSidebarWidth : ExpandedSidebarWidth;
        var animate = AppState.AnimationsEnabled;

        MainSidebar.Visibility = Visibility.Visible;
        MainSidebar.Opacity = 0;
        if (_sidebarCollapsed)
        {
            ApplySidebarAppearance(true, beforeReveal: false);
        }
        else
        {
            // Breite Darstellung wiederherstellen, aber noch transparent.
            ApplySidebarAppearance(false, beforeReveal: false);
            foreach (var el in GetSidebarFadeElements()) el.Opacity = 1;
        }

        // Inhalt und Navigation sofort zurückwechseln; die Sidebar blendet weich nach.
        Navigate(_returnView, _returnView == DemoView.Files ? AppState.CurrentFolder : null, true, true);

        if (animate)
        {
            AnimateSidebarWidth(targetWidth, 380);
            AnimateOpacityNow(SettingsSidebar, 0, 190);
            AnimateOpacityNow(MainSidebar, 1, 290);
            try { await Task.Delay(390, cts.Token); } catch { return; }
            if (_inSettings || cts != _settingsCts) return;
        }
        else
        {
            SidebarHost.Width = targetWidth;
            SettingsSidebar.Opacity = 0;
            MainSidebar.Opacity = 1;
        }

        SettingsSidebar.Visibility = Visibility.Collapsed;
        SettingsSidebar.Opacity = 0;
        MainSidebar.Visibility = Visibility.Visible;
        MainSidebar.Opacity = 1;
        SidebarHost.Width = targetWidth;
    }

    // ==================================================================
    //  Suche
    // ==================================================================

    private void SidebarSearchButton_Click(object sender, RoutedEventArgs e)
    {
        if (_inSettings) return;
        if (_searchOpen) CloseSearch(true);
        else OpenSearch();
    }

    private void OpenSearch()
    {
        if (_inSettings || _dialogOpen) return;
        _searchCts?.Cancel();
        _searchCts = new CancellationTokenSource();
        _searchOpen = true;
        _searchIsFlyout = _sidebarCollapsed;

        if (_searchIsFlyout)
        {
            CloseInlineSearchImmediately();
            _suppressSearchChange = true;
            FlyoutSearchBox.Text = string.Empty;
            _suppressSearchChange = false;
            FlyoutSearchPlaceholder.Visibility = Visibility.Visible;
            FlyoutEmptyHint.Text = "Tippe, um Termine, Notizen, Tasks, Projekte und Dateien zu finden.";
            FlyoutEmptyHint.Visibility = Visibility.Visible;
            FlyoutResultsList.Children.Clear();
            SearchFlyout.Margin = new Thickness(SidebarHost.ActualWidth + 18 + 14, 16, 0, 0);
            SearchFlyout.Visibility = Visibility.Visible;
            SearchFlyout.Opacity = 0;
            AnimateOpacityNow(SearchFlyout, 1, 190);
            SearchFlyoutTranslate.Y = 0;
            if (AppState.AnimationsEnabled)
            {
                SearchFlyoutTranslate.BeginAnimation(TranslateTransform.YProperty,
                    new DoubleAnimation(8, 0, TimeSpan.FromMilliseconds(220))
                    {
                        EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
                        FillBehavior = FillBehavior.Stop
                    });
            }
            FlyoutSearchBox.Focus();
            Keyboard.Focus(FlyoutSearchBox);
        }
        else
        {
            if (SearchFlyout.Visibility == Visibility.Visible)
            {
                SearchFlyout.Visibility = Visibility.Collapsed;
                SearchFlyout.Opacity = 0;
            }
            _suppressSearchChange = true;
            InlineSearchBox.Text = string.Empty;
            _suppressSearchChange = false;
            InlineSearchPlaceholder.Visibility = Visibility.Visible;
            SearchResultsCard.Visibility = Visibility.Collapsed;
            SearchResultsCard.Opacity = 1;
            InlineSearchPanel.Visibility = Visibility.Visible;
            InlineSearchPanel.Opacity = 0;
            InlineSearchPanel.Height = 0;
            AnimateHeightNow(InlineSearchPanel, InlineSearchOpenHeight, 250);
            AnimateOpacityNow(InlineSearchPanel, 1, 190);
            InlineSearchBox.Focus();
            Keyboard.Focus(InlineSearchBox);
        }
    }

    private void CloseInlineSearchImmediately()
    {
        InlineSearchPanel.BeginAnimation(HeightProperty, null);
        InlineSearchPanel.BeginAnimation(OpacityProperty, null);
        InlineSearchPanel.Height = 0;
        InlineSearchPanel.Opacity = 0;
        if (!_searchOpen || !_searchIsFlyout)
            InlineSearchPanel.Visibility = Visibility.Collapsed;
    }

    private void CloseSearch(bool clear)
    {
        var hadSearchSurface = _searchOpen ||
                               SearchFlyout.Visibility == Visibility.Visible ||
                               InlineSearchPanel.Visibility == Visibility.Visible ||
                               SearchResultsCard.Visibility == Visibility.Visible;
        if (!hadSearchSurface)
        {
            if (clear) ClearSearchText();
            return;
        }
        _searchOpen = false;
        _searchCts?.Cancel();
        var cts = new CancellationTokenSource();
        _searchCts = cts;

        SearchResultsCard.Visibility = Visibility.Collapsed;
        SearchResultsCard.Opacity = 1;

        if (clear) ClearSearchText();
        _ = CloseSearchVisualsAsync(cts);
    }

    private async Task CloseSearchVisualsAsync(CancellationTokenSource cts)
    {
        var animate = AppState.AnimationsEnabled;
        if (SearchFlyout.Visibility == Visibility.Visible)
        {
            if (animate)
            {
                AnimateOpacityNow(SearchFlyout, 0, 130);
                SearchFlyoutTranslate.Y = 0;
                SearchFlyoutTranslate.BeginAnimation(TranslateTransform.YProperty,
                    new DoubleAnimation(0, -4, TimeSpan.FromMilliseconds(140))
                    {
                        FillBehavior = FillBehavior.Stop
                    });
                try { await Task.Delay(145, cts.Token); } catch { return; }
            }
            if (cts.IsCancellationRequested) return;
            SearchFlyout.Visibility = Visibility.Collapsed;
            SearchFlyout.Opacity = 0;
        }

        if (InlineSearchPanel.Visibility == Visibility.Visible)
        {
            if (animate)
            {
                AnimateHeightNow(InlineSearchPanel, 0, 190);
                AnimateOpacityNow(InlineSearchPanel, 0, 140);
                try { await Task.Delay(200, cts.Token); } catch { return; }
            }
            if (cts.IsCancellationRequested) return;
            CloseInlineSearchImmediately();
            InlineSearchPanel.Visibility = Visibility.Collapsed;
            InlineSearchPanel.Opacity = 0;
        }
    }

    private void ClearSearchText()
    {
        _suppressSearchChange = true;
        InlineSearchBox.Text = string.Empty;
        FlyoutSearchBox.Text = string.Empty;
        InlineSearchPlaceholder.Visibility = Visibility.Visible;
        FlyoutSearchPlaceholder.Visibility = Visibility.Visible;
        FlyoutResultsList.Children.Clear();
        FlyoutEmptyHint.Visibility = Visibility.Visible;
        SearchResultsList.Children.Clear();
        SearchResultsCard.Visibility = Visibility.Collapsed;
        _suppressSearchChange = false;
    }

    private void InlineSearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_suppressSearchChange || !_searchOpen || _searchIsFlyout) return;
        var query = InlineSearchBox.Text;
        InlineSearchPlaceholder.Visibility = query.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (string.IsNullOrWhiteSpace(query))
        {
            SearchResultsCard.Visibility = Visibility.Collapsed;
            SearchResultsList.Children.Clear();
            return;
        }
        PopulateSearchResults(query, flyout: false);
    }

    private void FlyoutSearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_suppressSearchChange || !_searchOpen || !_searchIsFlyout) return;
        var query = FlyoutSearchBox.Text;
        FlyoutSearchPlaceholder.Visibility = query.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        PopulateSearchResults(query, flyout: true);
    }

    private void PopulateSearchResults(string query, bool flyout)
    {
        var results = LocalData.Search(query).Take(6).ToList();
        var host = flyout ? FlyoutResultsList : SearchResultsList;
        host.Children.Clear();

        if (flyout)
        {
            FlyoutEmptyHint.Visibility = results.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            if (results.Count == 0)
                FlyoutEmptyHint.Text = $"Keine Treffer für „{query.Trim()}“. Versuch es mit einem anderen Begriff.";
            foreach (var result in results)
                host.Children.Add(BuildSearchResultButton(result));
            return;
        }

        SearchResultsTitle.Text = $"SUCHERGEBNISSE · „{query.Trim().ToUpperInvariant()}“";
        SearchResultsCount.Text = results.Count == 1 ? "1 Treffer" : $"{results.Count} Treffer";
        if (results.Count == 0)
        {
            var empty = new TextBlock
            {
                Text = $"Keine Treffer für „{query.Trim()}“. Versuch es mit einem anderen Begriff.",
                Style = (Style)FindResource("BodyTextStyle"),
                Margin = new Thickness(10, 12, 10, 12)
            };
            host.Children.Add(empty);
        }
        foreach (var result in results)
            host.Children.Add(BuildSearchResultButton(result));

        SearchResultsCard.Margin = new Thickness(SidebarHost.ActualWidth + 18 + 12, 52, 0, 0);
        var wasHidden = SearchResultsCard.Visibility != Visibility.Visible;
        SearchResultsCard.Visibility = Visibility.Visible;
        if (wasHidden)
        {
            SearchResultsCard.Opacity = 1;
            SearchResultsTranslate.Y = 0;
            if (AppState.AnimationsEnabled)
            {
                AnimateOpacityNow(SearchResultsCard, 1, 150);
                SearchResultsTranslate.BeginAnimation(TranslateTransform.YProperty,
                    new DoubleAnimation(7, 0, TimeSpan.FromMilliseconds(190))
                    {
                        EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
                        FillBehavior = FillBehavior.Stop
                    });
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

    private void SearchBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        var query = sender is TextBox box ? box.Text : string.Empty;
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

    private void Window_PreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (_onboardingActive) return;
        if (!_searchOpen) return;
        var source = e.OriginalSource as DependencyObject;
        if (IsWithin(source, InlineSearchPanel) || IsWithin(source, SearchResultsCard) ||
            IsWithin(source, SearchFlyout) || IsWithin(source, SidebarSearchButton))
            return;
        CloseSearch(true);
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
            existing is null ? "Ein kleiner nächster Schritt" : "Aufgabe anpassen",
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
        ExitSettingsImmediately();
        BuildFolderEntries();
        UpdateSidebarCounts();
        _currentView = null;
        ViewHost.Content = null;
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
            AnimateOpacityNow(DialogScrim, 0, 160);
            var oldOpacity = DialogCard.Opacity;
            AnimateOpacityNow(DialogCard, 0, 150);
            var oldY = DialogTranslate.Y;
            DialogTranslate.Y = 10;
            DialogTranslate.BeginAnimation(TranslateTransform.YProperty,
                new DoubleAnimation(oldY > 0 ? oldY : 0, 10, TimeSpan.FromMilliseconds(160))
                {
                    FillBehavior = FillBehavior.Stop
                });
            DialogScale.BeginAnimation(ScaleTransform.ScaleXProperty,
                new DoubleAnimation(1, 0.972, TimeSpan.FromMilliseconds(160)) { FillBehavior = FillBehavior.Stop });
            DialogScale.BeginAnimation(ScaleTransform.ScaleYProperty,
                new DoubleAnimation(1, 0.972, TimeSpan.FromMilliseconds(160)) { FillBehavior = FillBehavior.Stop });
            await Task.Delay(170);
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
        Toast.Visibility = Visibility.Visible;
        Toast.Opacity = 1;
        ToastTranslate.Y = 0;
        if (AppState.AnimationsEnabled)
        {
            AnimateOpacityNow(Toast, 1, 200);
            ToastTranslate.BeginAnimation(TranslateTransform.YProperty,
                new DoubleAnimation(10, 0, TimeSpan.FromMilliseconds(240))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
                    FillBehavior = FillBehavior.Stop
                });
        }
        try { await Task.Delay(3100, cts.Token); } catch { return; }
        if (cts.IsCancellationRequested) return;
        if (AppState.AnimationsEnabled)
        {
            AnimateOpacityNow(Toast, 0, 180);
            ToastTranslate.Y = 0;
            ToastTranslate.BeginAnimation(TranslateTransform.YProperty,
                new DoubleAnimation(0, 6, TimeSpan.FromMilliseconds(190)) { FillBehavior = FillBehavior.Stop });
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
        element.BeginAnimation(OpacityProperty, null);
        var from = element.Opacity;
        if (!AppState.AnimationsEnabled || Math.Abs(from - target) < 0.001)
        {
            element.Opacity = target;
            return;
        }
        element.Opacity = target;
        element.BeginAnimation(OpacityProperty,
            MakeAnimation(from, target, milliseconds, new CubicEase { EasingMode = EasingMode.EaseOut }));
    }

    private void AnimateHeightNow(FrameworkElement element, double target, double milliseconds)
    {
        element.BeginAnimation(HeightProperty, null);
        var from = element.ActualHeight > 0.5 ? element.ActualHeight : element.Height;
        if (double.IsNaN(from) || from < 0) from = 0;
        if (!AppState.AnimationsEnabled || Math.Abs(from - target) < 0.5)
        {
            element.Height = target;
            return;
        }
        element.Height = target;
        element.BeginAnimation(HeightProperty,
            MakeAnimation(from, target, milliseconds, new CubicEase { EasingMode = EasingMode.EaseOut }));
    }

    private void AnimateTransformY(TranslateTransform transform, double from, double to, double milliseconds)
    {
        transform.BeginAnimation(TranslateTransform.YProperty, null);
        transform.Y = to;
        if (!AppState.AnimationsEnabled) return;
        transform.BeginAnimation(TranslateTransform.YProperty,
            MakeAnimation(from, to, milliseconds, new CubicEase { EasingMode = EasingMode.EaseOut }));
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
        if (MaximizeIcon is null) return;
        var maximized = WindowState == WindowState.Maximized;
        MaximizeIcon.Visibility = maximized ? Visibility.Collapsed : Visibility.Visible;
        RestoreIcon.Visibility = maximized ? Visibility.Visible : Visibility.Collapsed;
        MaximizeButton.ToolTip = maximized ? "Wiederherstellen" : "Maximieren";
        AutomationProperties.SetName(MaximizeButton, maximized ? "Wiederherstellen" : "Maximieren");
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
            if (_searchOpen)
            {
                CloseSearch(true);
                e.Handled = true;
                return;
            }
        }

        if (_dialogOpen || _inSettings) return;
        var modifiers = Keyboard.Modifiers;

        if (modifiers == ModifierKeys.Control && e.Key == Key.F)
        {
            OpenSearch();
            e.Handled = true;
            return;
        }
        if (modifiers == ModifierKeys.Control && e.Key == Key.B)
        {
            _ = SetSidebarCollapsedAsync(!_sidebarCollapsed);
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
