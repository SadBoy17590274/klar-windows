using System.Windows;
using System.Windows.Controls;
using KlarPrototype.Controls;
using KlarPrototype.Models;

namespace KlarPrototype.Views;

public partial class NotesView : UserControl
{
    public NotesView()
    {
        InitializeComponent();
        Refresh();
    }

    private MainWindow? Host => Window.GetWindow(this) as MainWindow;

    public void Refresh()
    {
        DataContext = LocalData.Notes
            .OrderByDescending(note => note.Pinned)
            .ThenByDescending(note => note.Updated)
            .ToList();
        EmptyState.Visibility = LocalData.Notes.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void NoteCard_OpenRequested(object? sender, NoteItem note)
        => Host?.OpenNoteDialog(note);
}
