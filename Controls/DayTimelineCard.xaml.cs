using System.Windows;
using System.Windows.Controls;
using KlarPrototype.Models;

namespace KlarPrototype.Controls;

public partial class DayTimelineCard : UserControl
{
    public DayTimelineCard()
    {
        InitializeComponent();
        Loaded += (_, _) => UpdateState();
        DataContextChanged += (_, _) => UpdateState();
    }

    private void UpdateState()
    {
        var count = (DataContext as TodayViewModel)?.TodayEvents.Count ?? 0;
        CountText.Text = count == 1 ? "1 Termin" : $"{count} Termine";
        EmptyHint.Visibility = count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }
}
