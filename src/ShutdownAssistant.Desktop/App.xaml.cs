using System.IO;
using System.Windows;
using ShutdownAssistant.Desktop.Services;
using ShutdownAssistant.Desktop.Themes;

namespace ShutdownAssistant.Desktop;

public partial class App : System.Windows.Application
{
    private TrayIconHost? _tray;
    private InstanceActivation? _instance;

    protected override void OnStartup(StartupEventArgs e)
    {
        _instance = new InstanceActivation();
        if (!_instance.IsPrimary)
        {
            try { InstanceActivation.SignalShow(); }
            catch { /* primary may be exiting */ }
            Shutdown();
            return;
        }

        base.OnStartup(e);
        ThemeManager.Initialize();

        if (!File.Exists(WizardWindow.WizardDonePath))
        {
            var wizard = new WizardWindow();
            var ok = wizard.ShowDialog() == true;
            if (!ok && !File.Exists(WizardWindow.WizardDonePath))
            {
                Shutdown();
                return;
            }
        }

        var main = new MainWindow();
        _tray = new TrayIconHost(main);
        MainWindow = main;
        _instance.StartListening(() => _tray?.ShowMainWindow());
        main.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _tray?.Dispose();
        _instance?.Dispose();
        base.OnExit(e);
    }
}
