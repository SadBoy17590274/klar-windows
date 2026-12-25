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
        DataContext = DemoData.Notes;
    }

    private MainWindow? Host => Window.GetWindow(this) as MainWindow;

    private void NewNote_Click(object sender, RoutedEventArgs e)
        => Host?.OpenNoteDialog(null);

    private void NoteCard_OpenRequested(object? sender, NoteItem note)
        => Host?.OpenNoteDialog(note);
}
