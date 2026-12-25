using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using KlarPrototype.Models;

namespace KlarPrototype.Controls;

public partial class SettingsSidebar : UserControl
{
    private readonly List<(SettingsCategory Category, Button Button, IconView Icon, TextBlock Label)> _items;
    private int _activeIndex = -1;

    public SettingsSidebar()
    {
        InitializeComponent();
        _items = new()
        {
            (SettingsCategory.Appearance, AppearanceButton, AppearanceIcon, AppearanceLabel),
            (SettingsCategory.General, GeneralButton, GeneralIcon, GeneralLabel),
            (SettingsCategory.Calendar, CalendarButton, CalendarIcon, CalendarLabel),
            (SettingsCategory.Data, DataButton, DataIcon, DataLabel)
        };
        foreach (var item in _items)
            AutomationProperties.SetName(item.Button, item.Label.Text);
        SetCategory(SettingsCategory.Appearance, false);
    }

    public event EventHandler<SettingsCategory>? CategoryChanged;
    public event EventHandler? BackRequested;

    public void SetCategory(SettingsCategory category, bool animate = true)
    {
        var accent = (Brush)FindResource("AccentBrush");
        for (var i = 0; i < _items.Count; i++)
        {
            var item = _items[i];
            var active = item.Category == category;
            if (active)
            {
                item.Icon.Foreground = accent;
                item.Icon.SetValue(OpacityProperty, 1d);
                item.Label.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimaryBrush");
                item.Label.FontWeight = FontWeights.SemiBold;
                item.Button.SetResourceReference(Control.BackgroundProperty, "SelectedBgBrush");
            }
            else
            {
                item.Icon.SetResourceReference(Control.ForegroundProperty, "TextSecondaryBrush");
                item.Label.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondaryBrush");
                item.Label.FontWeight = FontWeights.Medium;
                item.Button.Background = Brushes.Transparent;
            }
        }

        var index = _items.FindIndex(i => i.Category == category);
        if (index < 0) return;
        _activeIndex = index;
        AnimateIndicator(index, animate);
    }

    private void AnimateIndicator(int index, bool animate)
    {
        var target = index * 52d;
        if (animate && AppState.AnimationsEnabled)
        {
            var animation = new DoubleAnimation(target, TimeSpan.FromMilliseconds(320))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            IndicatorTransform.BeginAnimation(TranslateTransform.YProperty, animation);
        }
        else
        {
            IndicatorTransform.BeginAnimation(TranslateTransform.YProperty, null);
            IndicatorTransform.Y = target;
        }
    }

    private void Category_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string tag } || !Enum.TryParse<SettingsCategory>(tag, out var category)) return;
        if (_activeIndex == _items.FindIndex(i => i.Category == category)) return;
        SetCategory(category, true);
        CategoryChanged?.Invoke(this, category);
    }

    private void Back_Click(object sender, RoutedEventArgs e) => BackRequested?.Invoke(this, EventArgs.Empty);
}
