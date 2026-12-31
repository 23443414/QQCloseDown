using ShutdownAssistant.Contracts;

namespace ShutdownAssistant.Data.Repositories;

public sealed class MemberRepository(AppDb db)
{
    public void Upsert(string subjectId, MemberRole role, byte[]? totpSecretProtected, DateTimeOffset? expiresAt)
    {
        using var cmd = db.Connection.CreateCommand();
        cmd.CommandText =
            """
            INSERT INTO member(subject_id, role, totp_secret_protected, expires_at)
            VALUES($s,$r,$t,$e)
            ON CONFLICT(subject_id) DO UPDATE SET
              role=excluded.role,
              totp_secret_protected=excluded.totp_secret_protected,
              expires_at=excluded.expires_at
            """;
        cmd.Parameters.AddWithValue("$s", subjectId);
        cmd.Parameters.AddWithValue("$r", (int)role);
        cmd.Parameters.AddWithValue("$t", (object?)totpSecretProtected ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$e", (object?)expiresAt?.ToString("o") ?? DBNull.Value);
        cmd.ExecuteNonQuery();
    }

    public MemberRole? GetRole(string subjectId)
    {
        using var cmd = db.Connection.CreateCommand();
        cmd.CommandText = "SELECT role FROM member WHERE subject_id=$s";
        cmd.Parameters.AddWithValue("$s", subjectId);
        var result = cmd.ExecuteScalar();
        return result is null ? null : (MemberRole)Convert.ToInt32(result);
    }

    public byte[]? GetTotpSecretProtected(string subjectId)
    {
        using var cmd = db.Connection.CreateCommand();
        cmd.CommandText = "SELECT totp_secret_protected FROM member WHERE subject_id=$s";
        cmd.Parameters.AddWithValue("$s", subjectId);
        return cmd.ExecuteScalar() as byte[];
    }

    public IReadOnlyList<(string SubjectId, MemberRole Role)> List()
    {
        using var cmd = db.Connection.CreateCommand();
        cmd.CommandText = "SELECT subject_id, role FROM member ORDER BY id";
        using var reader = cmd.ExecuteReader();
        var list = new List<(string, MemberRole)>();
        while (reader.Read())
            list.Add((reader.GetString(0), (MemberRole)reader.GetInt32(1)));
        return list;
    }

    public void Delete(string subjectId)
    {
        using var cmd = db.Connection.CreateCommand();
        cmd.CommandText = "DELETE FROM member WHERE subject_id=$s";
        cmd.Parameters.AddWithValue("$s", subjectId);
        cmd.ExecuteNonQuery();
    }
}
