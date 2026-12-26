using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using KlarPrototype.Models;

namespace KlarPrototype.Controls;

public partial class NextEventCard : UserControl
{
    public NextEventCard()
    {
        InitializeComponent();
        Loaded += (_, _) => UpdateState();
        DataContextChanged += (_, _) => UpdateState();
    }

    public event EventHandler<CalendarEvent>? OpenRequested;
    public event EventHandler? AddRequested;

    private void UpdateState()
    {
        var hasEvent = DataContext is CalendarEvent;
        ContentRoot.Visibility = hasEvent ? Visibility.Visible : Visibility.Collapsed;
        EmptyRoot.Visibility = hasEvent ? Visibility.Collapsed : Visibility.Visible;
        AutomationProperties.SetName(CardButton, DataContext is CalendarEvent ev
            ? $"Nächster Termin: {ev.Title}"
            : "Termin für heute hinzufügen");
    }

    private void Card_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is CalendarEvent ev)
            OpenRequested?.Invoke(this, ev);
        else
            AddRequested?.Invoke(this, EventArgs.Empty);
    }
}
