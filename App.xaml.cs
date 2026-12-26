using System.Windows;
using System.Windows.Media;
using KlarPrototype.Models;
using KlarPrototype.Services;

namespace KlarPrototype;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        LocalStore.Load();
        RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.Default;
        ThemeManager.Apply(AppState.IsDark ? KlarPrototype.ThemeMode.Dark : KlarPrototype.ThemeMode.Light);
        ShutdownMode = ShutdownMode.OnMainWindowClose;
        var mainWindow = new MainWindow();
        MainWindow = mainWindow;
        mainWindow.Show();
    }
}
