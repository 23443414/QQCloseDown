using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using ShutdownAssistant.Contracts;
using ShutdownAssistant.Desktop.Services;
using ShutdownAssistant.Desktop.Themes;
using MessageBox = System.Windows.MessageBox;
using MessageBoxButton = System.Windows.MessageBoxButton;
using MessageBoxImage = System.Windows.MessageBoxImage;
using MessageBoxResult = System.Windows.MessageBoxResult;
using OpenFileDialog = Microsoft.Win32.OpenFileDialog;

namespace ShutdownAssistant.Desktop;

public partial class MainWindow : Window
{
    private readonly DesktopIpc _ipc = new();
    private readonly DispatcherTimer _timer;
    private CountdownWindow? _countdown;
    private string? _lastShownCode;
    private bool _sharedProtection;
    private bool _themeUiReady;

    public MainWindow()
    {
        InitializeComponent();
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += async (_, _) => await RefreshAsync();
        Loaded += async (_, _) =>
        {
            SyncThemeUi();
            _themeUiReady = true;
            _timer.Start();
            await RefreshAsync();
        };
    }

    private void Nav_Checked(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.RadioButton { Tag: string tag })
            return;

        PageHome.Visibility = Visibility.Collapsed;
        PageSafety.Visibility = Visibility.Collapsed;
        PageRemote.Visibility = Visibility.Collapsed;
        PageMaintain.Visibility = Visibility.Collapsed;
        PageTheme.Visibility = Visibility.Collapsed;

        switch (tag)
        {
            case "Safety":
                PageSafety.Visibility = Visibility.Visible;
                break;
            case "Remote":
                PageRemote.Visibility = Visibility.Visible;
                break;
            case "Maintain":
                PageMaintain.Visibility = Visibility.Visible;
                break;
            case "Theme":
                PageTheme.Visibility = Visibility.Visible;
                break;
            default:
                PageHome.Visibility = Visibility.Visible;
                break;
        }
    }

    private void SyncThemeUi()
    {
        var kind = ThemeManager.Current.Kind;
        ThemeBox.SelectedIndex = kind switch
        {
            ThemeKind.Sky => 1,
            ThemeKind.Custom => 2,
            _ => 0
        };
        CustomThemePanel.Visibility = kind == ThemeKind.Custom ? Visibility.Visible : Visibility.Collapsed;
        OverlaySlider.Value = ThemeManager.Current.CustomOverlayPercent;
        OverlayValueText.Text = $"{ThemeManager.Current.CustomOverlayPercent}%";
        CustomImagePathText.Text = string.IsNullOrWhiteSpace(ThemeManager.Current.CustomImagePath)
            ? "尚未选择图片"
            : ThemeManager.Current.CustomImagePath!;
    }

    private void ThemeBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_themeUiReady || ThemeBox.SelectedItem is not ComboBoxItem item)
            return;

        var tag = item.Tag as string ?? "Mint";
        var kind = tag switch
        {
            "Sky" => ThemeKind.Sky,
            "Custom" => ThemeKind.Custom,
            _ => ThemeKind.Mint
        };
        ThemeManager.SetKind(kind);
        CustomThemePanel.Visibility = kind == ThemeKind.Custom ? Visibility.Visible : Visibility.Collapsed;
    }

    private void PickImage_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title = "选择本地背景图片",
            Filter = "图片文件|*.jpg;*.jpeg;*.png;*.bmp;*.webp|所有文件|*.*",
            CheckFileExists = true
        };
        if (dlg.ShowDialog(this) != true)
            return;

        ThemeManager.SetCustomImage(dlg.FileName, (int)OverlaySlider.Value);
        CustomImagePathText.Text = dlg.FileName;
        ThemeBox.SelectedIndex = 2;
        CustomThemePanel.Visibility = Visibility.Visible;
    }

    private void ClearImage_Click(object sender, RoutedEventArgs e)
    {
        ThemeManager.Current.CustomImagePath = null;
        ThemeManager.SetKind(ThemeKind.Custom);
        CustomImagePathText.Text = "尚未选择图片";
    }

    private void OverlaySlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_themeUiReady)
            return;
        var pct = (int)OverlaySlider.Value;
        OverlayValueText.Text = $"{pct}%";
        ThemeManager.SetCustomOverlay(pct);
    }

    private async void Immediate_Click(object sender, RoutedEventArgs e)
    {
        var confirm = MessageBox.Show(this,
            "确定开始 30 秒倒计时？真实模式下电脑将关机，请先保存文件。模拟模式只记录结果。",
            "立即关机", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
        if (confirm == MessageBoxResult.Yes)
            await SendAsync(FixedAction.ScheduleImmediate);
    }

    private async void DelayCustom_Click(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(DelayBox.Text.Trim(), out var minutes) || minutes is < 1 or > 1440)
        {
            MessageBox.Show(this, "请输入 1–1440 之间的整数分钟。", "延迟无效");
            return;
        }

        await SendAsync(FixedAction.ScheduleDelay, delayMinutes: minutes);
    }

    private async void Absolute_Click(object sender, RoutedEventArgs e)
    {
        if (!TryParseLocalTime(TimeBox.Text, out var executeAt))
        {
            MessageBox.Show(this, "时间格式应为 HH:mm，例如 23:30。", "定点无效");
            return;
        }

        await SendAsync(FixedAction.ScheduleAbsolute, executeAt: executeAt);
    }

    private async void Recurring_Click(object sender, RoutedEventArgs e)
    {
        if (!TryParseLocalTime(TimeBox.Text, out var executeAt))
        {
            MessageBox.Show(this, "时间格式应为 HH:mm，例如 23:30。", "重复无效");
            return;
        }

        await SendAsync(FixedAction.ScheduleRecurringDaily, executeAt: executeAt);
    }

    private async void Cancel_Click(object sender, RoutedEventArgs e)
        => await SendAsync(FixedAction.Cancel);

    private async void Refresh_Click(object sender, RoutedEventArgs e)
        => await RefreshAsync();

    private async void Sim_Click(object sender, RoutedEventArgs e)
        => await SendAsync(FixedAction.SetSimulationMode);

    private async void Real_Click(object sender, RoutedEventArgs e)
    {
        var confirm = MessageBox.Show(
            this,
            "开启后，之后新建的计划将在到点时调用 shutdown.exe /s /t 0。确定？",
            "真实关机",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);
        if (confirm == MessageBoxResult.Yes)
            await SendAsync(FixedAction.EnableRealShutdown);
    }

    private async void ShareOn_Click(object sender, RoutedEventArgs e)
        => await SendAsync(FixedAction.SetSharedProtection, payload: "1");

    private async void ShareOff_Click(object sender, RoutedEventArgs e)
        => await SendAsync(FixedAction.SetSharedProtection, payload: "0");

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
            this,
            "进入维护模式将暂停远程与新预约，并备份数据库。确定？",
            "维护模式",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (confirm != MessageBoxResult.Yes)
            return;
        await SendAsync(FixedAction.EnterMaintenance);
    }

    private async void ExitMaintain_Click(object sender, RoutedEventArgs e)
        => await SendAsync(FixedAction.ExitMaintenance);

    private async void Reset_Click(object sender, RoutedEventArgs e)
    {
        var confirm = MessageBox.Show(
            this,
            "将清除全部成员、取消活动计划，并回到模拟/无远程入口。确定？",
            "重置所有权",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);
        if (confirm != MessageBoxResult.Yes)
            return;
        await SendAsync(FixedAction.ResetOwnership);
    }

    private async void Audit_Click(object sender, RoutedEventArgs e)
        => await LoadAuditAsync();

    private static bool TryParseLocalTime(string text, out DateTimeOffset executeAt)
    {
        executeAt = default;
        if (!TimeOnly.TryParseExact(text.Trim(), new[] { "H:mm", "HH:mm" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
            return false;

        var now = DateTimeOffset.Now;
        executeAt = new DateTimeOffset(now.Year, now.Month, now.Day, time.Hour, time.Minute, 0, now.Offset);
        if (executeAt <= now.AddMinutes(1))
            executeAt = executeAt.AddDays(1);
        return true;
    }

    private async Task SendAsync(
        FixedAction action,
        int? delayMinutes = null,
        DateTimeOffset? executeAt = null,
        string? payload = null)
    {
        try
        {
            var response = await _ipc.SendAsync(new IpcRequest(
                Guid.NewGuid().ToString("N"),
                action,
                null,
                delayMinutes,
                executeAt,
                null,
                Environment.UserName,
                payload));
            StatusText.Text = response.Ok ? "就绪" : $"{response.ErrorCode}: {response.Message}";
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            StatusText.Text = $"服务未连接：{ex.Message}";
        }
    }

    private async Task LoadAuditAsync()
    {
        try
        {
            var response = await _ipc.SendAsync(new IpcRequest(
                Guid.NewGuid().ToString("N"),
                FixedAction.QueryAudit,
                null, null, null, null, Environment.UserName));
            AuditBox.Text = response.Ok ? (response.Message ?? "") : $"{response.ErrorCode}: {response.Message}";
        }
        catch (Exception ex)
        {
            AuditBox.Text = ex.Message;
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
            MetaText.Text = response.Message ?? "";
            _sharedProtection = (response.Message ?? "").Contains("share=True", StringComparison.OrdinalIgnoreCase);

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
                _countdown ??= new CountdownWindow(p.TaskCode, p.ExecuteAt ?? DateTimeOffset.Now, _sharedProtection);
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
