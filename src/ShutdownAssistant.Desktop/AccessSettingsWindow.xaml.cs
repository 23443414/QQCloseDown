using System.Windows;
using ShutdownAssistant.Contracts;
using ShutdownAssistant.Desktop.Services;
using ShutdownAssistant.QQ;
using MessageBox = System.Windows.MessageBox;

namespace ShutdownAssistant.Desktop;

public partial class AccessSettingsWindow : Window
{
    private readonly DesktopIpc _ipc = new();

    public AccessSettingsWindow()
    {
        InitializeComponent();
        try
        {
            var options = QqConfigStore.Load();
            AppIdBox.Text = options.AppId ?? "";
            if (!string.IsNullOrEmpty(options.AppSecret))
                AppSecretBox.Password = options.AppSecret;
        }
        catch (Exception ex)
        {
            StatusText.Text = $"读取配置失败：{ex.Message}";
        }
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            QqConfigStore.Save(new QqOptions
            {
                AppId = AppIdBox.Text.Trim(),
                AppSecret = AppSecretBox.Password
            });
            StatusText.Text = "已保存。请重启 ShutdownAssistant.Service 后生效。";
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "保存失败");
        }
    }

    private async void Pair_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var response = await _ipc.SendAsync(new IpcRequest(
                Guid.NewGuid().ToString("N"),
                FixedAction.BeginPairing,
                null, null, null, null, Environment.UserName));
            PairCodeText.Text = response.Ok ? response.Message : $"{response.ErrorCode}: {response.Message}";
        }
        catch (Exception ex)
        {
            PairCodeText.Text = ex.Message;
        }
    }

    private async void Members_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var response = await _ipc.SendAsync(new IpcRequest(
                Guid.NewGuid().ToString("N"),
                FixedAction.ListMembers,
                null, null, null, null, Environment.UserName));
            MembersText.Text = response.Message ?? "";
        }
        catch (Exception ex)
        {
            MembersText.Text = ex.Message;
        }
    }
}
