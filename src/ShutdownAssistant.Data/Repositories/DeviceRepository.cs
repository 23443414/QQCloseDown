using ShutdownAssistant.Contracts;

namespace ShutdownAssistant.Data.Repositories;

public sealed class DeviceRepository
{
    private readonly AppDb _db;

    public DeviceRepository(AppDb db) => _db = db;

    public void EnsureDevice(string deviceId, string displayName, string timeZone)
    {
        using var cmd = _db.Connection.CreateCommand();
        cmd.CommandText =
            """
            INSERT INTO device(device_id, display_name, simulation, access_kind, time_zone, shared_protection)
            VALUES($id,$name,1,0,$tz,0)
            ON CONFLICT(device_id) DO NOTHING
            """;
        cmd.Parameters.AddWithValue("$id", deviceId);
        cmd.Parameters.AddWithValue("$name", displayName);
        cmd.Parameters.AddWithValue("$tz", timeZone);
        cmd.ExecuteNonQuery();
    }

    public bool IsSimulation(string deviceId)
    {
        using var cmd = _db.Connection.CreateCommand();
        cmd.CommandText = "SELECT simulation FROM device WHERE device_id=$id";
        cmd.Parameters.AddWithValue("$id", deviceId);
        var result = cmd.ExecuteScalar();
        return result is null || Convert.ToInt32(result) == 1;
    }

    public void SetSimulation(string deviceId, bool simulation)
    {
        using var cmd = _db.Connection.CreateCommand();
        cmd.CommandText = "UPDATE device SET simulation=$s WHERE device_id=$id";
        cmd.Parameters.AddWithValue("$s", simulation ? 1 : 0);
        cmd.Parameters.AddWithValue("$id", deviceId);
        cmd.ExecuteNonQuery();
    }

    public void SetAccessKind(string deviceId, AccessKind kind)
    {
        using var cmd = _db.Connection.CreateCommand();
        cmd.CommandText = "UPDATE device SET access_kind=$k WHERE device_id=$id";
        cmd.Parameters.AddWithValue("$k", (int)kind);
        cmd.Parameters.AddWithValue("$id", deviceId);
        cmd.ExecuteNonQuery();
    }
}
