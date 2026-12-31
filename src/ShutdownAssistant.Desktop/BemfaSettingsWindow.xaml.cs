using System.Windows;
using ShutdownAssistant.Bemfa;
using ShutdownAssistant.Contracts;
using ShutdownAssistant.Desktop.Services;
using MessageBox = System.Windows.MessageBox;

namespace ShutdownAssistant.Desktop;

public partial class BemfaSettingsWindow : Window
{
    private readonly DesktopIpc _ipc = new();

    public BemfaSettingsWindow()
    {
        InitializeComponent();
        var options = BemfaConfigStore.Load();
        if (!string.IsNullOrEmpty(options.Uid))
            UidBox.Password = options.Uid;
        ClientIdBox.Text = options.ClientId ?? "";
        CmdTopicBox.Text = options.CmdTopic;
        AckTopicBox.Text = options.AckTopic;
        StatusText.Text = options.IsConfigured
            ? "已配置。服务启动后会连接 MQTT TLS（bemfa.com:9503）。"
            : "未配置。";
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var uid = UidBox.Password.Trim();
            var options = new BemfaOptions
            {
                Uid = uid,
                ClientId = string.IsNullOrWhiteSpace(ClientIdBox.Text) ? uid : ClientIdBox.Text.Trim(),
                CmdTopic = string.IsNullOrWhiteSpace(CmdTopicBox.Text) ? "pcCmd01" : CmdTopicBox.Text.Trim(),
                AckTopic = string.IsNullOrWhiteSpace(AckTopicBox.Text) ? "pcAck01" : AckTopicBox.Text.Trim()
            };
            BemfaConfigStore.Save(options);
            if (options.IsConfigured)
            {
                await _ipc.SendAsync(new IpcRequest(
                    Guid.NewGuid().ToString("N"),
                    FixedAction.SetAccessKind,
                    null, null, null, null, Environment.UserName,
                    nameof(AccessKind.Bemfa)));
            }

            StatusText.Text = options.IsConfigured
                ? "已保存并把入口设为 Bemfa。请重启 ShutdownAssistant.Service 以连接 MQTT。"
                : "已保存空配置（不会连接）。";
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "保存失败");
        }
    }

    private async void Simulate_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var response = await _ipc.SendAsync(new IpcRequest(
                Guid.NewGuid().ToString("N"),
                FixedAction.ScheduleDelay,
                null,
                2,
                null,
                null,
                "bemfa-sim"));
            StatusText.Text = response.Ok
                ? $"模拟投递成功：{response.Plan?.TaskCode} @ {response.Plan?.ExecuteAt:HH:mm:ss}"
                : $"失败：{response.ErrorCode} {response.Message}";
        }
        catch (Exception ex)
        {
            StatusText.Text = $"服务未连接：{ex.Message}";
        }
    }
}
