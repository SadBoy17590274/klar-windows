using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using KlarPrototype.Models;

namespace KlarPrototype.Controls;

public partial class TodayTasksCard : UserControl
{
    public TodayTasksCard()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(UpdateProgress));
        Loaded += (_, _) => UpdateProgress();
    }

    private void Check_Changed(object sender, RoutedEventArgs e)
    {
        Dispatcher.BeginInvoke(DispatcherPriority.DataBind, new Action(UpdateProgress));
    }

    private void UpdateProgress()
    {
        if (DataContext is not TodayViewModel vm) return;
        var total = vm.DueTasks.Count;
        var done = vm.DueTasks.Count(t => t.IsDone);
        var open = total - done;
        OpenBadgeText.Text = $"{open} OFFEN";
        TodayProgress.Value = total == 0 ? 0 : done * 100.0 / total;
        TodayProgressText.Text = $"{done} von {total} erledigt";
        EmptyHint.Visibility = total == 0 ? Visibility.Visible : Visibility.Collapsed;
    }
}
