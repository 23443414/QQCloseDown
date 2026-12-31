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

    public CountdownWindow(string taskCode, DateTimeOffset executeAt)
    {
        _taskCode = taskCode;
        _executeAt = executeAt;
        InitializeComponent();
        InfoText.Text = $"任务 {_taskCode} 即将提交关机";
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
