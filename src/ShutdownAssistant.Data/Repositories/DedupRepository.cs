namespace ShutdownAssistant.Data.Repositories;

public sealed class DedupRepository(AppDb db)
{
    public bool TryMark(string messageKey, DateTimeOffset seenAt)
    {
        try
        {
            using var cmd = db.Connection.CreateCommand();
            cmd.CommandText = "INSERT INTO message_dedup(message_key, seen_at) VALUES($k,$a)";
            cmd.Parameters.AddWithValue("$k", messageKey);
            cmd.Parameters.AddWithValue("$a", seenAt.ToString("o"));
            cmd.ExecuteNonQuery();
            return true;
        }
        catch (Microsoft.Data.Sqlite.SqliteException ex) when (ex.SqliteErrorCode == 19)
        {
            return false;
        }
    }
}
