namespace ShutdownAssistant.Bemfa;

public sealed class BemfaOptions
{
    public string? Uid { get; set; }
    public string? ClientId { get; set; }
    public string CmdTopic { get; set; } = "pcCmd01";
    public string AckTopic { get; set; } = "pcAck01";

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(Uid) &&
        !string.IsNullOrWhiteSpace(ClientId);
}
