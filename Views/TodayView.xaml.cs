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
        RefreshDaySummary();
    }

    /// <summary>Aktualisiert die Zähler, ohne die gesamte Ansicht neu aufzubauen.</summary>
    public void RefreshDaySummary()
    {
        if (DataContext is not TodayViewModel viewModel) return;

        var events = viewModel.TodayEvents.Count;
        var openTasks = viewModel.DueTasks.Count(task => !task.IsDone);
        var pinnedNotes = viewModel.PinnedNotes.Count;

        SummaryEventsCount.Text = events.ToString();
        SummaryEventsLabel.Text = events == 1 ? "Termin" : "Termine";
        SummaryTasksCount.Text = openTasks.ToString();
        SummaryTasksLabel.Text = openTasks == 1 ? "offene Aufgabe" : "offene Aufgaben";
        SummaryNotesCount.Text = pinnedNotes.ToString();
        SummaryNotesLabel.Text = pinnedNotes == 1 ? "angepinnte Notiz" : "angepinnte Notizen";
        PinnedCountText.Text = pinnedNotes == 1 ? "1 Notiz" : $"{pinnedNotes} Notizen";
    }

    private void NextEventCard_OpenRequested(object? sender, CalendarEvent ev)
        => Host?.OpenEventDialog(ev, ev.Start);

    private void NextEventCard_AddRequested(object? sender, EventArgs e)
        => Host?.OpenEventDialog(null, DateTime.Today);

    private void NoteCard_OpenRequested(object? sender, NoteItem note)
        => Host?.OpenNoteDialog(note);
}
