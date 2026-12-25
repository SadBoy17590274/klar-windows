using System.Windows;
using System.Windows.Controls;
using KlarPrototype.Models;

namespace KlarPrototype.Controls;

public partial class ProjectCard : UserControl
{
    public ProjectCard()
    {
        InitializeComponent();
    }

    public event EventHandler<ProjectItem>? OpenRequested;

    private void Card_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is ProjectItem project)
            OpenRequested?.Invoke(this, project);
    }
}
