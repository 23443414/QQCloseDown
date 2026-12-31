using System.Windows;
using System.Windows.Threading;
using ShutdownAssistant.Contracts;
using ShutdownAssistant.Desktop.Services;
using MessageBox = System.Windows.MessageBox;
using MessageBoxButton = System.Windows.MessageBoxButton;
using MessageBoxImage = System.Windows.MessageBoxImage;
using MessageBoxResult = System.Windows.MessageBoxResult;

namespace ShutdownAssistant.Desktop;

public partial class MainWindow : Window
{
    private readonly DesktopIpc _ipc = new();
    private readonly DispatcherTimer _timer;
    private CountdownWindow? _countdown;
    private string? _lastShownCode;

    public MainWindow()
    {
        InitializeComponent();
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += async (_, _) => await RefreshAsync();
        Loaded += async (_, _) =>
        {
            _timer.Start();
            await RefreshAsync();
        };
        Closing += (_, e) =>
        {
            // Minimize-to-tray behavior is handled by TrayIconHost when available.
        };
    }

    private async void Immediate_Click(object sender, RoutedEventArgs e)
        => await SendAsync(FixedAction.ScheduleImmediate);

    private async void Delay2_Click(object sender, RoutedEventArgs e)
        => await SendAsync(FixedAction.ScheduleDelay, delayMinutes: 2);

    private async void Cancel_Click(object sender, RoutedEventArgs e)
        => await SendAsync(FixedAction.Cancel);

    private async void Refresh_Click(object sender, RoutedEventArgs e)
        => await RefreshAsync();

    private async void Sim_Click(object sender, RoutedEventArgs e)
        => await SendAsync(FixedAction.SetSimulationMode);

    private async void Real_Click(object sender, RoutedEventArgs e)
    {
        var confirm = MessageBox.Show(
            "开启后，之后新建的计划将在到点时调用 shutdown.exe /s /t 0。确定？",
            "真实关机",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);
        if (confirm == MessageBoxResult.Yes)
            await SendAsync(FixedAction.EnableRealShutdown);
    }

    private void Access_Click(object sender, RoutedEventArgs e)
    {
        var win = new AccessSettingsWindow { Owner = this };
        win.ShowDialog();
    }

    private void Bemfa_Click(object sender, RoutedEventArgs e)
    {
        var win = new BemfaSettingsWindow { Owner = this };
        win.ShowDialog();
    }

    private async void Maintain_Click(object sender, RoutedEventArgs e)
    {
        var confirm = MessageBox.Show(
            "进入维护模式将暂停远程与新预约，并备份数据库。确定？",
            "维护模式",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (confirm != MessageBoxResult.Yes)
            return;
        await SendAsync(FixedAction.EnterMaintenance);
    }

    private async Task SendAsync(FixedAction action, int? delayMinutes = null)
    {
        try
        {
            var response = await _ipc.SendAsync(new IpcRequest(
                Guid.NewGuid().ToString("N"),
                action,
                null,
                delayMinutes,
                null,
                null,
                Environment.UserName));
            StatusText.Text = response.Ok ? "就绪" : $"{response.ErrorCode}: {response.Message}";
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            StatusText.Text = $"服务未连接：{ex.Message}";
        }
    }

    private async Task RefreshAsync()
    {
        try
        {
            var response = await _ipc.SendAsync(new IpcRequest(
                Guid.NewGuid().ToString("N"),
                FixedAction.QueryStatus,
                null, null, null, null, Environment.UserName));

            StatusText.Text = response.Ok ? "已连接" : response.Message ?? "错误";
            if (response.Plan is null)
            {
                PlanText.Text = "当前无计划";
                _countdown?.Close();
                _countdown = null;
                _lastShownCode = null;
                return;
            }

            var p = response.Plan;
            PlanText.Text =
                $"任务 {p.TaskCode}\n状态 {p.Status}\n模式 {p.Mode}\n执行 {p.ExecuteAt:yyyy-MM-dd HH:mm:ss}\n{(p.Simulation ? "模拟" : "真实")}";

            if (p.Status == PlanStatus.Countdown && _lastShownCode != p.TaskCode)
            {
                _lastShownCode = p.TaskCode;
                _countdown ??= new CountdownWindow(p.TaskCode, p.ExecuteAt ?? DateTimeOffset.Now);
                if (!_countdown.IsVisible)
                    _countdown.Show();
            }
        }
        catch (Exception ex)
        {
            StatusText.Text = $"服务未连接：{ex.Message}";
        }
    }
}
