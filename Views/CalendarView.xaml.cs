using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using KlarPrototype.Controls;
using KlarPrototype.Models;

namespace KlarPrototype.Views;

public partial class CalendarView : UserControl
{
    private DateTime _displayMonth = new(LocalData.Today.Year, LocalData.Today.Month, 1);
    private DateTime _selectedDate = LocalData.Today;
    private int _maxEventsPerDay = 3;
    private bool _isAnimating;
    private bool _loaded;

    private static readonly string[] WeekdayShort = { "SO", "MO", "DI", "MI", "DO", "FR", "SA" };

    public CalendarView()
    {
        InitializeComponent();
        Loaded += (_, _) => _loaded = true;
        Unloaded += (_, _) => _loaded = false;
        RefreshHeader();
        BuildWeekdays();
        BuildMonth();
    }

    private MainWindow? Host => Window.GetWindow(this) as MainWindow;

    public DateTime SelectedDate => _selectedDate;

    /// <summary>Wird von den Einstellungen aufgerufen, wenn der Wochenbeginn wechselt.</summary>
    public void RefreshWeekStart()
    {
        BuildWeekdays();
        BuildMonth();
    }

    /// <summary>Aktualisiert die Monatsansicht, ohne den ausgewählten Monat zu verlassen.</summary>
    public void RefreshData()
    {
        RefreshHeader();
        BuildMonth();
    }

    private void RefreshHeader()
    {
        Header.Title = GermanFormat.Capitalize(_displayMonth.ToString("MMMM yyyy", GermanFormat.Culture));
    }

    private void BuildWeekdays()
    {
        WeekdayHost.Children.Clear();
        var start = (int)AppState.WeekStart;
        for (var i = 0; i < 7; i++)
        {
            var day = (start + i) % 7;
            var text = new TextBlock
            {
                Text = WeekdayShort[day],
                FontFamily = (FontFamily)FindResource("TextFont"),
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            text.SetResourceReference(TextBlock.ForegroundProperty,
                day is 0 or 6 ? "TextTertiaryBrush" : "TextSecondaryBrush");
            WeekdayHost.Children.Add(text);
        }
    }

    private void BuildMonth()
    {
        DaysHost.Children.Clear();
        var first = new DateTime(_displayMonth.Year, _displayMonth.Month, 1);
        var offset = ((int)first.DayOfWeek - (int)AppState.WeekStart + 7) % 7;
        var gridStart = first.AddDays(-offset);
        var accent = (Brush)FindResource("AccentBrush");
        var displayFont = (FontFamily)FindResource("DisplayFont");
        var textFont = (FontFamily)FindResource("TextFont");

        for (var i = 0; i < 42; i++)
        {
            var date = gridStart.AddDays(i);
            var isOutside = date.Month != _displayMonth.Month;
            var isToday = date.Date == LocalData.Today;
            var isSelected = date.Date == _selectedDate.Date;
            var row = i / 7;
            var col = i % 7;

            var button = new Button
            {
                Tag = date,
                Style = (Style)FindResource("CalendarDayButtonStyle"),
                BorderThickness = new Thickness(isSelected ? 1.5 : 0,
                    isSelected ? 1.5 : 0,
                    isSelected ? 1.5 : (col == 6 ? 0 : 1),
                    isSelected ? 1.5 : (row == 5 ? 0 : 1))
            };
            AutomationProperties.SetName(button,
                $"{GermanFormat.LongDate(date)}, {date:yyyy}" + (isToday ? ", heute" : string.Empty));

            if (isSelected)
            {
                button.BorderBrush = accent;
                button.SetResourceReference(Control.BackgroundProperty, "SelectedBgBrush");
            }
            else if (isOutside)
            {
                button.SetResourceReference(Control.BackgroundProperty, "OutsideDayBgBrush");
                button.SetResourceReference(Control.BorderBrushProperty, "BorderBrush");
            }
            else
            {
                button.Background = Brushes.Transparent;
                button.SetResourceReference(Control.BorderBrushProperty, "BorderBrush");
            }

            button.Click += DayButton_Click;

            var content = new Grid();
            content.RowDefinitions.Add(new RowDefinition { Height = new GridLength(28) });
            content.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var dayCircle = new Border
            {
                Width = 28,
                Height = 28,
                CornerRadius = new CornerRadius(14),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top
            };
            if (isToday) dayCircle.Background = accent;

            var number = new TextBlock
            {
                Text = date.Day.ToString(),
                FontFamily = displayFont,
                FontSize = 13.5,
                FontWeight = isToday ? FontWeights.SemiBold : FontWeights.Medium,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            if (isToday)
            {
                number.SetResourceReference(TextBlock.ForegroundProperty, "OnAccentBrush");
            }
            else
            {
                number.SetResourceReference(TextBlock.ForegroundProperty,
                    isOutside || col is 0 or 6 ? "TextTertiaryBrush" : "TextPrimaryBrush");
            }
            dayCircle.Child = number;
            Grid.SetRow(dayCircle, 0);
            content.Children.Add(dayCircle);

            var dayEvents = LocalData.Events.Where(e => e.Start.Date == date.Date).OrderBy(e => e.Start).ToList();
            var eventsPanel = new StackPanel { Margin = new Thickness(0, 5, 0, 0) };
            if (dayEvents.Count > 0)
            {
                ToolTipService.SetToolTip(button, string.Join("\n",
                    dayEvents.Select(e => $"{e.Start:HH:mm}  {e.Title}")));
            }
            foreach (var ev in dayEvents.Take(_maxEventsPerDay))
            {
                var chip = BuildEventChip(ev, textFont, accent, isOutside);
                eventsPanel.Children.Add(chip);
            }
            Grid.SetRow(eventsPanel, 1);
            content.Children.Add(eventsPanel);

            button.Content = content;
            DaysHost.Children.Add(button);
        }
    }

    private Border BuildEventChip(CalendarEvent ev, FontFamily textFont, Brush accent, bool muted)
    {
        var chip = new Border
        {
            Height = 20,
            CornerRadius = new CornerRadius(7),
            Padding = new Thickness(6, 0, 6, 0),
            Margin = new Thickness(0, 0, 0, 3),
            Cursor = Cursors.Hand,
            Opacity = muted ? 0.7 : 1,
            ToolTip = $"{ev.Title} · {ev.TimeRange} · {ev.Place} – klicken zum Bearbeiten"
        };
        chip.SetResourceReference(Border.BackgroundProperty, "ChipBgBrush");

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var dot = new Ellipse
        {
            Width = 6,
            Height = 6,
            Fill = accent,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Left
        };
        Grid.SetColumn(dot, 0);
        grid.Children.Add(dot);

        var title = new TextBlock
        {
            Text = ev.Title,
            FontFamily = textFont,
            FontSize = 11,
            FontWeight = FontWeights.Medium,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center
        };
        title.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimaryBrush");
        Grid.SetColumn(title, 1);
        grid.Children.Add(title);
        chip.Child = grid;

        chip.PreviewMouseLeftButtonDown += (_, args) =>
        {
            args.Handled = true;
            _selectedDate = ev.Start.Date;
            Host?.OpenEventDialog(ev, ev.Start);
            BuildMonth();
        };
        return chip;
    }

    private void DayButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isAnimating) return;
        if (sender is not Button { Tag: DateTime date }) return;
        var oldMonth = _displayMonth;
        _selectedDate = date.Date;
        _displayMonth = new DateTime(date.Year, date.Month, 1);
        if (_displayMonth != oldMonth)
        {
            _ = AnimateMonthChangeAsync(oldMonth, _displayMonth);
        }
        else
        {
            BuildMonth();
        }
    }

    private void Previous_Click(object sender, RoutedEventArgs e) => _ = ShiftMonthAsync(-1);
    private void Next_Click(object sender, RoutedEventArgs e) => _ = ShiftMonthAsync(1);

    private void Today_Click(object sender, RoutedEventArgs e)
    {
        var targetMonth = new DateTime(LocalData.Today.Year, LocalData.Today.Month, 1);
        _selectedDate = LocalData.Today;
        if (targetMonth != _displayMonth)
        {
            _ = AnimateMonthChangeAsync(_displayMonth, targetMonth);
        }
        else
        {
            RefreshHeader();
            BuildMonth();
        }
    }

    private async Task ShiftMonthAsync(int delta)
    {
        if (_isAnimating) return;
        var old = _displayMonth;
        var target = old.AddMonths(delta);
        await AnimateMonthChangeAsync(old, target, delta);
    }

    private async Task AnimateMonthChangeAsync(DateTime oldMonth, DateTime newMonth, int? knownDirection = null)
    {
        if (_isAnimating) return;
        _isAnimating = true;
        var direction = knownDirection ?? (newMonth < oldMonth ? -1 : 1);

        if (!AppState.AnimationsEnabled)
        {
            _displayMonth = newMonth;
            RefreshHeader();
            BuildMonth();
            _isAnimating = false;
            return;
        }

        try
        {
            await AnimateCalendarContentAsync(outgoing: true, direction);
            _displayMonth = newMonth;
            RefreshHeader();
            BuildMonth();
            await AnimateCalendarContentAsync(outgoing: false, direction);
        }
        finally
        {
            _isAnimating = false;
        }
    }

    private Task AnimateCalendarContentAsync(bool outgoing, int direction)
    {
        var tcs = new TaskCompletionSource();
        // Hinaus beschleunigen, hereingleiten und ausklingen lassen. Das wirkt
        // ruhiger als ein abrupt startender EaseOut beim Hinausblenden.
        var ease = new CubicEase { EasingMode = outgoing ? EasingMode.EaseIn : EasingMode.EaseOut };
        var duration = TimeSpan.FromMilliseconds(outgoing ? 120 : 240);
        var fromX = outgoing ? 0 : direction > 0 ? 30 : -30;
        var toX = outgoing ? (direction > 0 ? -30 : 30) : 0;
        var fromOpacity = outgoing ? 1 : 0;
        var toOpacity = outgoing ? 0 : 1;

        var xAnim = new DoubleAnimation(fromX, toX, duration) { EasingFunction = ease };
        var oAnim = new DoubleAnimation(fromOpacity, toOpacity, duration) { EasingFunction = ease };
        oAnim.Completed += (_, _) => tcs.TrySetResult();
        MonthTranslate.BeginAnimation(TranslateTransform.XProperty, xAnim);
        MonthContent.BeginAnimation(OpacityProperty, oAnim);
        return tcs.Task;
    }

    private void MonthClip_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (e.NewSize.Width <= 0 || e.NewSize.Height <= 0) return;
        MonthClip.Clip = new RectangleGeometry(new Rect(0, 0, e.NewSize.Width, e.NewSize.Height), 23, 23);
    }

    private void DaysHost_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        // Drei Termine passen nur in ausreichend hohe Tageszellen; sonst bleiben
        // alle Termine im Tooltip erreichbar und die Zelle bleibt aufgeräumt.
        var next = e.NewSize.Height >= 660 ? 3 : e.NewSize.Height >= 560 ? 2 : 1;
        if (next == _maxEventsPerDay) return;
        _maxEventsPerDay = next;
        if (_loaded) Dispatcher.BeginInvoke(new Action(BuildMonth));
    }
}
