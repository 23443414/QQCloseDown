using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace ShutdownAssistant.QQ;

[SupportedOSPlatform("windows")]
public static class QqConfigStore
{
    public static string ConfigPath =>
        Path.Combine(
            Environment.GetEnvironmentVariable("SHUTDOWN_ASSISTANT_DATA")
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ShutdownAssistant", "dev"),
            "qq.cred");

    public static QqOptions Load()
    {
        if (!File.Exists(ConfigPath))
            return new QqOptions();

        var protectedBytes = File.ReadAllBytes(ConfigPath);
        var json = Encoding.UTF8.GetString(ProtectedData.Unprotect(protectedBytes, null, DataProtectionScope.LocalMachine));
        return JsonSerializer.Deserialize<QqOptions>(json) ?? new QqOptions();
    }

    public static void Save(QqOptions options)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(ConfigPath)!);
        var json = JsonSerializer.Serialize(options);
        var protectedBytes = ProtectedData.Protect(Encoding.UTF8.GetBytes(json), null, DataProtectionScope.LocalMachine);
        File.WriteAllBytes(ConfigPath, protectedBytes);
    }
}
