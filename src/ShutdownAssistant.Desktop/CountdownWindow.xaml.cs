using System.Windows;
using System.Windows.Threading;
using ShutdownAssistant.Contracts;
using ShutdownAssistant.Desktop.Services;
using MessageBox = System.Windows.MessageBox;

namespace ShutdownAssistant.Desktop;

public partial class CountdownWindow : Window
{
    private readonly string _taskCode;
    private readonly DateTimeOffset _executeAt;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(200) };

    public CountdownWindow(string taskCode, DateTimeOffset executeAt, bool sharedProtection = false)
    {
        _taskCode = taskCode;
        _executeAt = executeAt;
        InitializeComponent();
        InfoText.Text = $"任务 {_taskCode} 即将提交关机";
        if (sharedProtection)
        {
            ShareHint.Visibility = Visibility.Visible;
            ConsentButton.Visibility = Visibility.Visible;
        }

        _timer.Tick += (_, _) => UpdateRemain();
        Loaded += (_, _) =>
        {
            UpdateRemain();
            _timer.Start();
        };
        Closed += (_, _) => _timer.Stop();
    }

    private void UpdateRemain()
    {
        var remain = _executeAt - DateTimeOffset.Now;
        if (remain < TimeSpan.Zero) remain = TimeSpan.Zero;
        RemainText.Text = remain.ToString(@"mm\:ss");
    }

    private async void Consent_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var ipc = new DesktopIpc();
            await ipc.SendAsync(new IpcRequest(
                Guid.NewGuid().ToString("N"),
                FixedAction.ConfirmPending,
                _taskCode,
                null, null, null,
                Environment.UserName,
                "shared-consent"));
            ShareHint.Text = "已同意，到点将继续提交关机。";
            ConsentButton.IsEnabled = false;
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "同意失败");
        }
    }

    private async void Cancel_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var ipc = new DesktopIpc();
            await ipc.SendAsync(new IpcRequest(
                Guid.NewGuid().ToString("N"),
                FixedAction.Cancel,
                _taskCode,
                null, null, null,
                Environment.UserName));
            Close();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "取消失败");
        }
    }
}
