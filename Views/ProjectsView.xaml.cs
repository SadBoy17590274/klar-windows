using System.Windows;
using System.Windows.Controls;
using KlarPrototype.Models;

namespace KlarPrototype.Views;

public partial class ProjectsView : UserControl
{
    public ProjectsView()
    {
        InitializeComponent();
        Refresh();
    }

    private MainWindow? Host => Window.GetWindow(this) as MainWindow;

    public void Refresh()
    {
        DataContext = LocalData.Projects;
        EmptyState.Visibility = LocalData.Projects.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void NewProject_Click(object sender, RoutedEventArgs e)
        => Host?.OpenProjectDialog(null);

    private void ProjectCard_OpenRequested(object? sender, ProjectItem project)
        => Host?.OpenProjectDialog(project);
}
