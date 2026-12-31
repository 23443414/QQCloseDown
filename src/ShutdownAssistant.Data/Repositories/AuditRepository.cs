namespace ShutdownAssistant.Data.Repositories;

public sealed class AuditRepository(AppDb db)
{
    public void Write(string action, string detail)
    {
        using var cmd = db.Connection.CreateCommand();
        cmd.CommandText = "INSERT INTO audit_log(at, action, detail) VALUES($a,$c,$d)";
        cmd.Parameters.AddWithValue("$a", DateTimeOffset.Now.ToString("o"));
        cmd.Parameters.AddWithValue("$c", action);
        cmd.Parameters.AddWithValue("$d", detail);
        cmd.ExecuteNonQuery();
        PurgeOlderThan(TimeSpan.FromDays(30));
    }

    public IReadOnlyList<string> Recent(int take = 50)
    {
        using var cmd = db.Connection.CreateCommand();
        cmd.CommandText = "SELECT at, action, detail FROM audit_log ORDER BY id DESC LIMIT $n";
        cmd.Parameters.AddWithValue("$n", take);
        using var reader = cmd.ExecuteReader();
        var list = new List<string>();
        while (reader.Read())
            list.Add($"{reader.GetString(0)} | {reader.GetString(1)} | {reader.GetString(2)}");
        return list;
    }

    private void PurgeOlderThan(TimeSpan age)
    {
        var cutoff = DateTimeOffset.Now.Subtract(age).ToString("o");
        using var cmd = db.Connection.CreateCommand();
        cmd.CommandText = "DELETE FROM audit_log WHERE at < $c";
        cmd.Parameters.AddWithValue("$c", cutoff);
        cmd.ExecuteNonQuery();
    }
}
