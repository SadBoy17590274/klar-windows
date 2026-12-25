using System.Windows;
using System.Windows.Controls;
using KlarPrototype.Models;

namespace KlarPrototype.Controls;

public partial class NoteCard : UserControl
{
    public NoteCard()
    {
        InitializeComponent();
    }

    public event EventHandler<NoteItem>? OpenRequested;

    private void Card_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is NoteItem note)
            OpenRequested?.Invoke(this, note);
    }
}
