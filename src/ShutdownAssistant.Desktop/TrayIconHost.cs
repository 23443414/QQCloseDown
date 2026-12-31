using System.Windows;
using System.Windows.Forms;

namespace ShutdownAssistant.Desktop;

public sealed class TrayIconHost : IDisposable
{
    private readonly NotifyIcon _icon;
    private readonly Window _window;

    public TrayIconHost(Window window)
    {
        _window = window;
        _icon = new NotifyIcon
        {
            Text = "Windows 关机助手",
            Visible = true,
            Icon = System.Drawing.SystemIcons.Application
        };
        _icon.DoubleClick += (_, _) => ShowWindow();
        _icon.ContextMenuStrip = new ContextMenuStrip();
        _icon.ContextMenuStrip.Items.Add("打开", null, (_, _) => ShowWindow());
        _icon.ContextMenuStrip.Items.Add("退出", null, (_, _) =>
        {
            _icon.Visible = false;
            System.Windows.Application.Current.Shutdown();
        });

        _window.StateChanged += (_, _) =>
        {
            if (_window.WindowState == WindowState.Minimized)
            {
                _window.Hide();
            }
        };
    }

    private void ShowWindow()
    {
        _window.Show();
        _window.WindowState = WindowState.Normal;
        _window.Activate();
    }

    public void Dispose() => _icon.Dispose();
}
