namespace ShutdownAssistant.QQ;

public sealed class QqOptions
{
    public string? AppId { get; set; }
    public string? AppSecret { get; set; }

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(AppId) &&
        !string.IsNullOrWhiteSpace(AppSecret);
}
