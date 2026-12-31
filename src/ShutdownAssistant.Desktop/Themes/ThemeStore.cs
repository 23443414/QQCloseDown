using System.IO;
using System.Text.Json;

namespace ShutdownAssistant.Desktop.Themes;

public static class ThemeStore
{
    public static string ConfigPath =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ShutdownAssistant", "dev", "ui-theme.json");

    public static ThemeSettings Load()
    {
        try
        {
            if (!File.Exists(ConfigPath))
                return new ThemeSettings();
            return JsonSerializer.Deserialize<ThemeSettings>(File.ReadAllText(ConfigPath)) ?? new ThemeSettings();
        }
        catch
        {
            return new ThemeSettings();
        }
    }

    public static void Save(ThemeSettings settings)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(ConfigPath)!);
        File.WriteAllText(ConfigPath, JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true }));
    }
}
