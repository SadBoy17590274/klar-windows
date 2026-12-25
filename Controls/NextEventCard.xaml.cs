using System.Windows;
using System.Windows.Controls;
using KlarPrototype.Models;

namespace KlarPrototype.Controls;

public partial class NextEventCard : UserControl
{
    public NextEventCard()
    {
        InitializeComponent();
    }

    public event EventHandler<CalendarEvent>? OpenRequested;

    private void Card_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is CalendarEvent ev)
            OpenRequested?.Invoke(this, ev);
    }
}
