using Microsoft.Data.Sqlite;
using ShutdownAssistant.Contracts;
using ShutdownAssistant.Core.Plans;
using ShutdownAssistant.Data;
using ShutdownAssistant.Data.Repositories;

namespace ShutdownAssistant.Data.Tests;

public class PlanRepositoryTests
{
    [Fact]
    public void Second_active_plan_is_rejected()
    {
        var file = Path.Combine(Path.GetTempPath(), "sa-test-" + Guid.NewGuid() + ".db");
        try
        {
            using (var db = new AppDb(file))
            {
                var repo = new PlanRepository(db);
                var now = DateTimeOffset.UtcNow;
                var p1 = Plan.CreatePending("AAAA", PlanMode.DelayMinutes, now.AddMinutes(5), true, now);
                var p2 = Plan.CreatePending("BBBB", PlanMode.DelayMinutes, now.AddMinutes(6), true, now);
                Assert.True(repo.TryInsertActive(p1, "local", "owner", out _));
                Assert.False(repo.TryInsertActive(p2, "local", "owner", out var err));
                Assert.Equal("ACTIVE_PLAN_EXISTS", err);
            }

            SqliteConnection.ClearAllPools();
        }
        finally
        {
            try
            {
                if (File.Exists(file))
                    File.Delete(file);
            }
            catch (IOException)
            {
                // Best-effort cleanup on Windows file locks.
            }
        }
    }
}
