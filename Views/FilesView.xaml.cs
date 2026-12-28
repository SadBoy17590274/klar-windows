using System.Windows;
using System.Windows.Controls;
using KlarPrototype.Controls;
using KlarPrototype.Models;

namespace KlarPrototype.Views;

public partial class FilesView : UserControl
{
    public FilesView()
    {
        InitializeComponent();
        Reload();
    }

    private MainWindow? Host => Window.GetWindow(this) as MainWindow;

    public void Reload()
    {
        var files = LocalData.Files.ToList();
        Header.Title = "Dateien";
        Header.Subtitle = files.Count == 1
            ? "1 Datei · lokal auf diesem Gerät gespeichert."
            : $"{files.Count} Dateien · lokal auf diesem Gerät gespeichert.";
        FilesList.ItemsSource = files;

        EmptyState.Visibility = files.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        EmptyTitle.Text = "Noch keine Dateien";
        EmptyText.Text = "Mit „Datei“ oben rechts öffnest du den Datei-Manager von Windows. Klar kopiert die ausgewählte Datei in deinen lokalen Datenordner.";
    }

    private void FileCard_OpenRequested(object? sender, FileItem file)
        => Host?.OpenStoredFile(file);
}
