using System.Windows;
using System.Windows.Controls;
using KlarPrototype.Models;

namespace KlarPrototype.Views;

public partial class ProjectsView : UserControl
{
    public ProjectsView()
    {
        InitializeComponent();
        DataContext = DemoData.Projects;
    }

    private MainWindow? Host => Window.GetWindow(this) as MainWindow;

    private void NewProject_Click(object sender, RoutedEventArgs e)
        => Host?.OpenProjectDialog(null);

    private void ProjectCard_OpenRequested(object? sender, ProjectItem project)
        => Host?.OpenProjectDialog(project);
}
