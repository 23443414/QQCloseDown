using System.IO;
using System.Windows;
using System.Windows.Controls;
using ShutdownAssistant.Contracts;
using ShutdownAssistant.Desktop.Services;
using WpfTextBox = System.Windows.Controls.TextBox;
using WpfRadioButton = System.Windows.Controls.RadioButton;
using WpfTextBlock = System.Windows.Controls.TextBlock;
using WpfTextWrapping = System.Windows.TextWrapping;
using WpfThickness = System.Windows.Thickness;

namespace ShutdownAssistant.Desktop;

public partial class WizardWindow : Window
{
    private int _step;
    private readonly WpfTextBox _nameBox = new() { Text = "书房电脑", Margin = new WpfThickness(0, 8, 0, 0) };
    private readonly WpfRadioButton _localOnly = new() { Content = "仅使用本机定时（推荐）", IsChecked = true, Margin = new WpfThickness(0, 8, 0, 0) };
    private readonly WpfRadioButton _laterPhone = new() { Content = "安装后配置 iPhone 控制", Margin = new WpfThickness(0, 4, 0, 0) };
    private readonly WpfTextBlock _status = new() { TextWrapping = WpfTextWrapping.Wrap, Margin = new WpfThickness(0, 12, 0, 0) };

    public WizardWindow()
    {
        InitializeComponent();
        ShowStep();
    }

    public static string WizardDonePath =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ShutdownAssistant", "dev", "wizard.done");

    private void ShowStep()
    {
        StepPanel.Children.Clear();
        BackButton.IsEnabled = _step > 0;
        NextButton.Content = _step >= 2 ? "完成" : "下一步";

        switch (_step)
        {
            case 0:
                TitleText.Text = "确认设备与安装环境";
                StepPanel.Children.Add(new WpfTextBlock
                {
                    TextWrapping = WpfTextWrapping.Wrap,
                    Text = $"系统：{Environment.OSVersion}\n架构：{System.Runtime.InteropServices.RuntimeInformation.OSArchitecture}\n支持 Windows 10/11。本机模式不需要联网。"
                });
                break;
            case 1:
                TitleText.Text = "命名电脑并选择模式";
                StepPanel.Children.Add(new WpfTextBlock { Text = "电脑显示名" });
                StepPanel.Children.Add(_nameBox);
                StepPanel.Children.Add(_localOnly);
                StepPanel.Children.Add(_laterPhone);
                StepPanel.Children.Add(new WpfTextBlock
                {
                    Margin = new WpfThickness(0, 12, 0, 0),
                    TextWrapping = WpfTextWrapping.Wrap,
                    Text = "默认开启模拟模式：倒计时与日志会运行，但不会真正关机。"
                });
                break;
            default:
                TitleText.Text = "两分钟模拟预约";
                StepPanel.Children.Add(new WpfTextBlock
                {
                    TextWrapping = WpfTextWrapping.Wrap,
                    Text = "点击下一步将预约 2 分钟后的模拟关机。可在主界面取消。完成后会标记向导已完成。"
                });
                StepPanel.Children.Add(_status);
                break;
        }
    }

    private void Back_Click(object sender, RoutedEventArgs e)
    {
        _step = Math.Max(0, _step - 1);
        ShowStep();
    }

    private async void Next_Click(object sender, RoutedEventArgs e)
    {
        if (_step < 2)
        {
            _step++;
            ShowStep();
            return;
        }

        NextButton.IsEnabled = false;
        _status.Text = "正在保存设备名并预约模拟关机…";
        try
        {
            var ipc = new DesktopIpc();
            var name = string.IsNullOrWhiteSpace(_nameBox.Text) ? "本机" : _nameBox.Text.Trim();
            var rename = await ipc.SendAsync(new IpcRequest(
                Guid.NewGuid().ToString("N"),
                FixedAction.SetDeviceName,
                null, null, null, null,
                "wizard",
                name));
            if (!rename.Ok)
            {
                _status.Text = $"命名失败：{rename.ErrorCode} {rename.Message}\n请先启动后台服务再试。";
                NextButton.IsEnabled = true;
                return;
            }

            var response = await ipc.SendAsync(new IpcRequest(
                Guid.NewGuid().ToString("N"),
                FixedAction.ScheduleDelay,
                null,
                2,
                null,
                null,
                "wizard"));

            if (!response.Ok)
            {
                _status.Text = $"失败：{response.ErrorCode} {response.Message}\n请先启动后台服务再试。";
                NextButton.IsEnabled = true;
                return;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(WizardDonePath)!);
            await File.WriteAllTextAsync(WizardDonePath, name);
            DialogResult = true;
            Close();
        }
        catch (Exception ex)
        {
            _status.Text = $"无法连接服务：{ex.Message}\n请先运行 ShutdownAssistant.Service。";
            NextButton.IsEnabled = true;
        }
    }
}
