using System.IO;
using System.Windows;
using System.Windows.Controls;
using ShutdownAssistant.Contracts;
using ShutdownAssistant.Desktop.Services;
using WpfTextBox = System.Windows.Controls.TextBox;
using WpfTextBlock = System.Windows.Controls.TextBlock;
using WpfTextWrapping = System.Windows.TextWrapping;
using WpfThickness = System.Windows.Thickness;

namespace ShutdownAssistant.Desktop;

public partial class WizardWindow : Window
{
    private int _step;
    private readonly WpfTextBox _nameBox = new() { Text = "书房电脑", Margin = new WpfThickness(0, 8, 0, 0) };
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
                TitleText.Text = "为这台电脑命名";
                StepPanel.Children.Add(new WpfTextBlock { Text = "电脑显示名" });
                StepPanel.Children.Add(_nameBox);
                StepPanel.Children.Add(new WpfTextBlock
                {
                    Margin = new WpfThickness(0, 12, 0, 0),
                    TextWrapping = WpfTextWrapping.Wrap,
                    Text = "每台电脑使用不同的名称，方便区分。本机定时可离线使用，也可以稍后在“远程接入”中配置手机控制。"
                });
                break;
            default:
                TitleText.Text = "准备完成设置";
                StepPanel.Children.Add(new WpfTextBlock
                {
                    TextWrapping = WpfTextWrapping.Wrap,
                    Text = "点击“完成”保存电脑名称，不会创建关机计划。\n\n想试用定时？先在“安全设置”中开启模拟模式，再到“本机定时”预约 2 分钟。"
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
        _status.Text = "正在保存电脑名称…";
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
