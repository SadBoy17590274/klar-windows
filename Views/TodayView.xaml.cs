using System.Windows;
using System.Windows.Controls;
using KlarPrototype.Controls;
using KlarPrototype.Models;

namespace KlarPrototype.Views;

public partial class TodayView : UserControl
{
    public TodayView()
    {
        InitializeComponent();
        DataContext = DemoData.CreateTodayViewModel();
    }

    private MainWindow? Host => Window.GetWindow(this) as MainWindow;

    private void QuickAdd_Click(object sender, RoutedEventArgs e)
        => Host?.OpenEventDialog(null, DateTime.Today);

    private void NextEventCard_OpenRequested(object? sender, CalendarEvent ev)
        => Host?.OpenEventDialog(ev, ev.Start);

    private void NoteCard_OpenRequested(object? sender, NoteItem note)
        => Host?.OpenNoteDialog(note);
}
