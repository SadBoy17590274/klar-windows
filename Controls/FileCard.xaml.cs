using System.Windows;
using System.Windows.Controls;
using KlarPrototype.Models;

namespace KlarPrototype.Controls;

public partial class FileCard : UserControl
{
    public FileCard()
    {
        InitializeComponent();
    }

    public event EventHandler<FileItem>? OpenRequested;

    private void Card_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is FileItem file)
            OpenRequested?.Invoke(this, file);
    }
}
