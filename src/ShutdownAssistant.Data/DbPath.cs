namespace ShutdownAssistant.Data;

public static class DbPath
{
    public static string GetDirectory()
    {
        var overridePath = Environment.GetEnvironmentVariable("SHUTDOWN_ASSISTANT_DATA");
        if (!string.IsNullOrWhiteSpace(overridePath))
            return overridePath;

        var root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(root, "ShutdownAssistant", "dev");
    }

    public static string GetDbFile() => Path.Combine(GetDirectory(), "app.db");
}
