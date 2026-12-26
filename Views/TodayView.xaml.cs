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
        RefreshData();
    }

    private MainWindow? Host => Window.GetWindow(this) as MainWindow;

    public void RefreshData()
    {
        var viewModel = LocalData.CreateTodayViewModel();
        DataContext = viewModel;
        PinnedEmptyState.Visibility = viewModel.PinnedNotes.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void QuickAdd_Click(object sender, RoutedEventArgs e)
        => Host?.OpenEventDialog(null, DateTime.Today);

    private void NextEventCard_OpenRequested(object? sender, CalendarEvent ev)
        => Host?.OpenEventDialog(ev, ev.Start);

    private void NextEventCard_AddRequested(object? sender, EventArgs e)
        => Host?.OpenEventDialog(null, DateTime.Today);

    private void NoteCard_OpenRequested(object? sender, NoteItem note)
        => Host?.OpenNoteDialog(note);
}
