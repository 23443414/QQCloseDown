using System.Windows;
using System.Windows.Forms;

namespace ShutdownAssistant.Desktop;

public sealed class TrayIconHost : IDisposable
{
    private readonly NotifyIcon _icon;
    private readonly System.Drawing.Icon _trayImage;
    private readonly Window _window;

    public TrayIconHost(Window window)
    {
        _window = window;
        using var iconStream = System.Windows.Application.GetResourceStream(
            new Uri("pack://application:,,,/Assets/ShutdownAssistant.ico")).Stream;
        _trayImage = new System.Drawing.Icon(iconStream, SystemInformation.SmallIconSize);
        _icon = new NotifyIcon
        {
            Text = "Windows 关机助手",
            Icon = _trayImage,
            Visible = true
        };
        _icon.DoubleClick += (_, _) => ShowMainWindow();
        _icon.ContextMenuStrip = new ContextMenuStrip();
        _icon.ContextMenuStrip.Items.Add("打开", null, (_, _) => ShowMainWindow());
        _icon.ContextMenuStrip.Items.Add("退出", null, (_, _) =>
        {
            _icon.Visible = false;
            System.Windows.Application.Current.Shutdown();
        });

        _window.StateChanged += (_, _) =>
        {
            if (_window.WindowState == WindowState.Minimized)
                _window.Hide();
        };
    }

    public void ShowMainWindow()
    {
        if (!_window.Dispatcher.CheckAccess())
        {
            _window.Dispatcher.Invoke(ShowMainWindow);
            return;
        }

        _window.Show();
        _window.WindowState = WindowState.Normal;
        _window.Activate();
        _window.Topmost = true;
        _window.Topmost = false;
        _window.Focus();
    }

    public void Dispose()
    {
        _icon.Dispose();
        _trayImage.Dispose();
    }
}
