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

    public void SetFolder(string folder)
    {
        if (!DemoData.FilesByFolder.TryGetValue(folder, out var files)) return;
        Header.Title = folder;
        Header.Subtitle = $"{files.Count} Dateien · Beispieldaten für den Prototyp.";
        FilesList.ItemsSource = files;
    }

    private void NewFile_Click(object sender, RoutedEventArgs e)
        => Host?.ShowPrototypeHint("Datei hinzufügen", "Die Dateiauswahl wird mit der echten App eingebaut. Im Prototyp werden keine Dateien angefasst.");

    private void FileCard_OpenRequested(object? sender, FileItem file)
        => Host?.ShowPrototypeHint(file.Title, "Dateien werden im Prototyp nur gezeigt – noch nicht geöffnet oder verändert.");
}
