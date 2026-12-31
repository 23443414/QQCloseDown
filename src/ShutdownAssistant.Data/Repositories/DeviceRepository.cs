using ShutdownAssistant.Contracts;

namespace ShutdownAssistant.Data.Repositories;

public sealed class DeviceRepository(AppDb db)
{
    public void EnsureDevice(string deviceId, string displayName, string timeZone)
    {
        using var cmd = db.Connection.CreateCommand();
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
        using var cmd = db.Connection.CreateCommand();
        cmd.CommandText = "SELECT simulation FROM device WHERE device_id=$id";
        cmd.Parameters.AddWithValue("$id", deviceId);
        var result = cmd.ExecuteScalar();
        return result is null || Convert.ToInt32(result) == 1;
    }

    public bool IsSharedProtection(string deviceId)
    {
        using var cmd = db.Connection.CreateCommand();
        cmd.CommandText = "SELECT shared_protection FROM device WHERE device_id=$id";
        cmd.Parameters.AddWithValue("$id", deviceId);
        var result = cmd.ExecuteScalar();
        return result is not null && Convert.ToInt32(result) == 1;
    }

    public AccessKind GetAccessKind(string deviceId)
    {
        using var cmd = db.Connection.CreateCommand();
        cmd.CommandText = "SELECT access_kind FROM device WHERE device_id=$id";
        cmd.Parameters.AddWithValue("$id", deviceId);
        var result = cmd.ExecuteScalar();
        return result is null ? AccessKind.None : (AccessKind)Convert.ToInt32(result);
    }

    public string? GetDisplayName(string deviceId)
    {
        using var cmd = db.Connection.CreateCommand();
        cmd.CommandText = "SELECT display_name FROM device WHERE device_id=$id";
        cmd.Parameters.AddWithValue("$id", deviceId);
        return cmd.ExecuteScalar() as string;
    }

    public void SetSimulation(string deviceId, bool simulation)
    {
        using var cmd = db.Connection.CreateCommand();
        cmd.CommandText = "UPDATE device SET simulation=$s WHERE device_id=$id";
        cmd.Parameters.AddWithValue("$s", simulation ? 1 : 0);
        cmd.Parameters.AddWithValue("$id", deviceId);
        cmd.ExecuteNonQuery();
    }

    public void SetAccessKind(string deviceId, AccessKind kind)
    {
        using var cmd = db.Connection.CreateCommand();
        cmd.CommandText = "UPDATE device SET access_kind=$k WHERE device_id=$id";
        cmd.Parameters.AddWithValue("$k", (int)kind);
        cmd.Parameters.AddWithValue("$id", deviceId);
        cmd.ExecuteNonQuery();
    }

    public void SetSharedProtection(string deviceId, bool enabled)
    {
        using var cmd = db.Connection.CreateCommand();
        cmd.CommandText = "UPDATE device SET shared_protection=$s WHERE device_id=$id";
        cmd.Parameters.AddWithValue("$s", enabled ? 1 : 0);
        cmd.Parameters.AddWithValue("$id", deviceId);
        cmd.ExecuteNonQuery();
    }

    public void SetDisplayName(string deviceId, string displayName)
    {
        EnsureDevice(deviceId, displayName, TimeZoneInfo.Local.Id);
        using var cmd = db.Connection.CreateCommand();
        cmd.CommandText = "UPDATE device SET display_name=$n WHERE device_id=$id";
        cmd.Parameters.AddWithValue("$n", displayName);
        cmd.Parameters.AddWithValue("$id", deviceId);
        cmd.ExecuteNonQuery();
    }

    public string RotateDeviceId(string oldDeviceId)
    {
        var newId = "dev-" + Guid.NewGuid().ToString("N")[..12];
        using var cmd = db.Connection.CreateCommand();
        cmd.CommandText =
            """
            UPDATE device
            SET device_id=$n, simulation=1, access_kind=0, shared_protection=0, display_name='本机'
            WHERE device_id=$o
            """;
        cmd.Parameters.AddWithValue("$n", newId);
        cmd.Parameters.AddWithValue("$o", oldDeviceId);
        if (cmd.ExecuteNonQuery() == 0)
            EnsureDevice(newId, "本机", TimeZoneInfo.Local.Id);
        return newId;
    }
}
