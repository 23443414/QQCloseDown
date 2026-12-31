using ShutdownAssistant.Contracts;
using ShutdownAssistant.Core.Plans;

namespace ShutdownAssistant.Data.Repositories;

public sealed class PlanRepository
{
    private readonly AppDb _db;

    public PlanRepository(AppDb db) => _db = db;

    public bool TryInsertActive(Plan plan, string source, string? operatorId, out string? error)
    {
        using var tx = _db.Connection.BeginTransaction();
        using (var check = _db.Connection.CreateCommand())
        {
            check.Transaction = tx;
            check.CommandText = "SELECT COUNT(1) FROM plan WHERE status IN (0,1,2)";
            if (Convert.ToInt32(check.ExecuteScalar()) > 0)
            {
                error = "ACTIVE_PLAN_EXISTS";
                return false;
            }
        }

        using var insert = _db.Connection.CreateCommand();
        insert.Transaction = tx;
        insert.CommandText =
            """
            INSERT INTO plan(task_code,status,mode,execute_at,simulation,source,operator_id,created_at)
            VALUES($c,$s,$m,$e,$sim,$src,$op,$ca)
            """;
        insert.Parameters.AddWithValue("$c", plan.TaskCode);
        insert.Parameters.AddWithValue("$s", (int)plan.Status);
        insert.Parameters.AddWithValue("$m", (int)plan.Mode);
        insert.Parameters.AddWithValue("$e", (object?)plan.ExecuteAt?.ToString("o") ?? DBNull.Value);
        insert.Parameters.AddWithValue("$sim", plan.Simulation ? 1 : 0);
        insert.Parameters.AddWithValue("$src", source);
        insert.Parameters.AddWithValue("$op", (object?)operatorId ?? DBNull.Value);
        insert.Parameters.AddWithValue("$ca", plan.CreatedAt.ToString("o"));
        insert.ExecuteNonQuery();
        tx.Commit();
        error = null;
        return true;
    }

    public void UpdateStatus(string taskCode, PlanStatus status)
    {
        using var cmd = _db.Connection.CreateCommand();
        cmd.CommandText = "UPDATE plan SET status=$s WHERE task_code=$c";
        cmd.Parameters.AddWithValue("$s", (int)status);
        cmd.Parameters.AddWithValue("$c", taskCode);
        cmd.ExecuteNonQuery();
    }
}
