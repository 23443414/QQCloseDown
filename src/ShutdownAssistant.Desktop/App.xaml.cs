using System.IO;
using System.Windows;

namespace ShutdownAssistant.Desktop;

public partial class App : System.Windows.Application
{
    private TrayIconHost? _tray;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        Window main;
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

        main = new MainWindow();
        _tray = new TrayIconHost(main);
        MainWindow = main;
        main.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _tray?.Dispose();
        base.OnExit(e);
    }
}
