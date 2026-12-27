using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using KlarPrototype.Models;
using KlarPrototype.Services;

namespace KlarPrototype;

public partial class App : Application
{
    /// <summary>Stabile Taskleisten-Identität, passend zu den Installer-Verknüpfungen.</summary>
    public const string AppUserModelId = "SadBoy17590274.Klar.Desktop";

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int SetCurrentProcessExplicitAppUserModelID(string appUserModelId);

    protected override void OnStartup(StartupEventArgs e)
    {
        // Vor dem ersten Fenster setzen, damit Windows Taskleiste und Verknüpfungen
        // derselben App-Gruppe zuordnet und das aktuelle Fenster-Icon verwendet.
        _ = SetCurrentProcessExplicitAppUserModelID(AppUserModelId);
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
