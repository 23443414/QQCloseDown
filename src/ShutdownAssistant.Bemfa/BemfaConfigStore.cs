using System.Text.Json;

namespace ShutdownAssistant.Bemfa;

public static class BemfaConfigStore
{
    public static string ConfigPath =>
        Path.Combine(
            Environment.GetEnvironmentVariable("SHUTDOWN_ASSISTANT_DATA")
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ShutdownAssistant", "dev"),
            "bemfa.json");

    public static BemfaOptions Load()
    {
        if (!File.Exists(ConfigPath))
            return new BemfaOptions();
        return JsonSerializer.Deserialize<BemfaOptions>(File.ReadAllText(ConfigPath)) ?? new BemfaOptions();
    }

    public static void Save(BemfaOptions options)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(ConfigPath)!);
        File.WriteAllText(ConfigPath, JsonSerializer.Serialize(options, new JsonSerializerOptions { WriteIndented = true }));
    }
}
