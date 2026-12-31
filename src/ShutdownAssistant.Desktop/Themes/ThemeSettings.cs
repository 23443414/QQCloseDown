namespace ShutdownAssistant.Desktop.Themes;

public sealed class ThemeSettings
{
    public ThemeKind Kind { get; set; } = ThemeKind.Mint;
    public string? CustomImagePath { get; set; }
    /// <summary>0–100, higher = more white veil over photo for readability.</summary>
    public int CustomOverlayPercent { get; set; } = 72;
}
