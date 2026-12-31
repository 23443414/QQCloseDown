using ShutdownAssistant.Contracts;
using ShutdownAssistant.Core.Plans;

namespace ShutdownAssistant.Data.Repositories;

public sealed class PlanQuery
{
    private readonly AppDb _db;

    public PlanQuery(AppDb db) => _db = db;

    public Plan? GetActive()
    {
        using var cmd = _db.Connection.CreateCommand();
        cmd.CommandText =
            """
            SELECT task_code, status, mode, execute_at, simulation, created_at
            FROM plan WHERE status IN (0,1,2) ORDER BY created_at LIMIT 1
            """;
        using var reader = cmd.ExecuteReader();
        if (!reader.Read())
            return null;

        return Hydrate(reader);
    }

    public IReadOnlyList<Plan> GetSchedulable()
    {
        using var cmd = _db.Connection.CreateCommand();
        cmd.CommandText =
            """
            SELECT task_code, status, mode, execute_at, simulation, created_at
            FROM plan WHERE status IN (1,2)
            """;
        using var reader = cmd.ExecuteReader();
        var list = new List<Plan>();
        while (reader.Read())
            list.Add(Hydrate(reader));
        return list;
    }

    private static Plan Hydrate(Microsoft.Data.Sqlite.SqliteDataReader reader)
    {
        var code = reader.GetString(0);
        var status = (PlanStatus)reader.GetInt32(1);
        var mode = (PlanMode)reader.GetInt32(2);
        DateTimeOffset? executeAt = reader.IsDBNull(3) ? null : DateTimeOffset.Parse(reader.GetString(3));
        var simulation = reader.GetInt32(4) == 1;
        var createdAt = DateTimeOffset.Parse(reader.GetString(5));
        return Plan.Restore(code, mode, executeAt, simulation, createdAt, status);
    }
}
