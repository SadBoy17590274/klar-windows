using System.Windows;
using System.Windows.Controls;
using KlarPrototype.Controls;
using KlarPrototype.Models;

namespace KlarPrototype.Views;

public partial class FilesView : UserControl
{
    public FilesView(string folder)
    {
        InitializeComponent();
        SetFolder(folder);
    }

    private MainWindow? Host => Window.GetWindow(this) as MainWindow;

    public void Reload() => SetFolder(AppState.CurrentFolder);

    public void SetFolder(string folder)
    {
        var files = LocalData.FilesForFolder(folder);
        Header.Title = string.IsNullOrWhiteSpace(folder) ? "Dateien" : folder;
        Header.Subtitle = files.Count == 1
            ? "1 Datei · lokal auf diesem Gerät gespeichert."
            : $"{files.Count} Dateien · lokal auf diesem Gerät gespeichert.";
        FilesList.ItemsSource = files;

        var hasFolder = !string.IsNullOrWhiteSpace(folder);
        EmptyState.Visibility = files.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        EmptyTitle.Text = hasFolder ? "Noch keine Dateien" : "Noch keine Ordner";
        EmptyText.Text = hasFolder
            ? "Mit „Datei“ oben rechts fügst du eine Datei hinzu. Klar kopiert sie in deinen lokalen Datenordner."
            : "Lege oben unter „Dateien“ über das Plus deinen ersten Ordner an. Danach kannst du Dateien hinzufügen.";
    }

    private void NewFile_Click(object sender, RoutedEventArgs e)
        => Host?.AddFileFromDisk();

    private void FileCard_OpenRequested(object? sender, FileItem file)
        => Host?.OpenStoredFile(file);
}
