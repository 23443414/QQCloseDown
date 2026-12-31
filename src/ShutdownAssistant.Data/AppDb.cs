using Microsoft.Data.Sqlite;

namespace ShutdownAssistant.Data;

public sealed class AppDb : IDisposable
{
    private readonly SqliteConnection _conn;

    public SqliteConnection Connection => _conn;

    public AppDb(string? dbFile = null)
    {
        var file = dbFile ?? DbPath.GetDbFile();
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        _conn = new SqliteConnection($"Data Source={file}");
        _conn.Open();
        using var cmd = _conn.CreateCommand();
        cmd.CommandText = File.ReadAllText(FindMigration());
        cmd.ExecuteNonQuery();
    }

    private static string FindMigration()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Migrations", "001_init.sql");
        if (File.Exists(path))
            return path;
        return Path.Combine(AppContext.BaseDirectory, "001_init.sql");
    }

    public void Dispose() => _conn.Dispose();
}
