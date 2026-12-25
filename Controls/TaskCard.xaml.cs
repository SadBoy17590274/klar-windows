using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using KlarPrototype.Models;

namespace KlarPrototype.Controls;

public partial class TaskCard : UserControl
{
    public TaskCard()
    {
        InitializeComponent();
    }

    public event EventHandler? CompletionChanged;
    public event EventHandler<TaskItem>? DeleteRequested;

    private void Check_Changed(object sender, RoutedEventArgs e)
    {
        // Checked feuert, bevor das Zwei-Wege-Binding seinen Wert sicher zugestellt hat.
        Dispatcher.BeginInvoke(DispatcherPriority.DataBind,
            new Action(() => CompletionChanged?.Invoke(this, EventArgs.Empty)));
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is TaskItem task)
            DeleteRequested?.Invoke(this, task);
    }
}
