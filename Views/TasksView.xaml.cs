using System.Windows;
using System.Windows.Controls;
using KlarPrototype.Controls;
using KlarPrototype.Models;

namespace KlarPrototype.Views;

public partial class TasksView : UserControl
{
    private TextBlock? _summaryText;
    private ProgressBar? _summaryProgress;

    public TasksView()
    {
        InitializeComponent();
        Refresh();
        Loaded += (_, _) => UpdateProgress();
    }

    private MainWindow? Host => Window.GetWindow(this) as MainWindow;

    public void Refresh()
    {
        DataContext = LocalData.Tasks;
        UpdateProgress();
    }

    private void NewTask_Click(object sender, RoutedEventArgs e)
        => Host?.OpenTaskDialog(null);

    private void TaskCard_CompletionChanged(object? sender, EventArgs e) => UpdateProgress();

    private void TaskCard_DeleteRequested(object? sender, TaskItem task)
        => Host?.OpenDeleteTaskDialog(task);

    private void UpdateProgress()
    {
        if (_summaryText is null || _summaryProgress is null)
        {
            _summaryText = Motion.FindVisualChildren<TextBlock>(Header).FirstOrDefault(t => Equals(t.Tag, "SummaryText"));
            _summaryProgress = Motion.FindVisualChildren<ProgressBar>(Header).FirstOrDefault(p => Equals(p.Tag, "SummaryProgress"));
        }
        if (_summaryText is null || _summaryProgress is null) return;
        var total = LocalData.Tasks.Count;
        var done = LocalData.Tasks.Count(t => t.IsDone);
        _summaryText.Text = $"{done} von {total} erledigt";
        _summaryProgress.Value = total == 0 ? 0 : done * 100.0 / total;
        EmptyState.Visibility = total == 0 ? Visibility.Visible : Visibility.Collapsed;
    }
}
