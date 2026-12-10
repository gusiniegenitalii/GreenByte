using System.Data.Common;
using Greenbyte.Application.Players;

namespace Greenbyte.Infrastructure;

/// <summary>
/// Хранилище игроков в PostgreSQL. Работает через абстракции ADO.NET (DbConnection),
/// поэтому от Npgsql зависит только регистрация подключения.
/// </summary>
public sealed class PostgresPlayerStore(Func<DbConnection> openConnection) : IPlayerStore
{
    public async Task<PlayerAccount> CreateGuestAsync(string tokenHash, CancellationToken ct)
    {
        await using var conn = openConnection();
        await conn.OpenAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        var id = Guid.NewGuid();
        var username = "guest-" + id.ToString("N")[..8];
        await Execute(conn, tx, "INSERT INTO users (id, username, token_hash) VALUES (@id, @username, @hash)",
            ct, ("id", id), ("username", username), ("hash", tokenHash));
        await Execute(conn, tx, "INSERT INTO player_profiles (user_id, display_name) VALUES (@id, @username)",
            ct, ("id", id), ("username", username));
        await tx.CommitAsync(ct);
        return new PlayerAccount(id, username);
    }

    public async Task<Guid?> FindByTokenHashAsync(string tokenHash, CancellationToken ct)
    {
        await using var conn = openConnection();
        await conn.OpenAsync(ct);
        await using var cmd = Command(conn, null, "SELECT id FROM users WHERE token_hash = @hash", ("hash", tokenHash));
        return await cmd.ExecuteScalarAsync(ct) is Guid id ? id : null;
    }

    public async Task<PlayerState?> GetStateAsync(Guid playerId, CancellationToken ct)
    {
        await using var conn = openConnection();
        await conn.OpenAsync(ct);
        return await ReadState(conn, null, playerId, ct);
    }

    public async Task<T?> UpdateAsync<T>(Guid playerId, Func<PlayerState, (ProgressChanges Changes, T Result)> decide,
        CancellationToken ct) where T : class
    {
        await using var conn = openConnection();
        await conn.OpenAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);
        try
        {
            // блокировка строки игрока: два одновременных запуска не начислят опыт дважды
            await using (var lockCmd = Command(conn, tx,
                             "SELECT 1 FROM player_profiles WHERE user_id = @id FOR UPDATE", ("id", playerId)))
            {
                if (await lockCmd.ExecuteScalarAsync(ct) is null)
                {
                    await tx.RollbackAsync(ct);
                    return null;
                }
            }

            var state = await ReadState(conn, tx, playerId, ct)
                        ?? throw new InvalidOperationException("Player disappeared during update.");
            var (changes, result) = decide(state);
            await Write(conn, tx, playerId, changes, ct);
            await tx.CommitAsync(ct);
            return result;
        }
        catch
        {
            await tx.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public async Task<IReadOnlyList<SavedProgram>> ListProgramsAsync(Guid playerId, CancellationToken ct)
    {
        await using var conn = openConnection();
        await conn.OpenAsync(ct);
        await using var cmd = Command(conn, null,
            "SELECT id, name, source, updated_at FROM programs WHERE user_id = @id ORDER BY updated_at DESC, name",
            ("id", playerId));
        await using var reader = await cmd.ExecuteReaderAsync(ct);

        var list = new List<SavedProgram>();
        while (await reader.ReadAsync(ct))
            list.Add(new SavedProgram(reader.GetGuid(0), reader.GetString(1), reader.GetString(2), reader.GetDateTime(3)));
        return list;
    }

    public async Task<SavedProgram> UpsertProgramAsync(Guid playerId, string name, string source, CancellationToken ct)
    {
        await using var conn = openConnection();
        await conn.OpenAsync(ct);
        await using var cmd = Command(conn, null,
            "INSERT INTO programs (user_id, name, source) VALUES (@id, @name, @source) " +
            "ON CONFLICT (user_id, name) DO UPDATE SET source = EXCLUDED.source, updated_at = now() " +
            "RETURNING id, updated_at",
            ("id", playerId), ("name", name), ("source", source));
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        await reader.ReadAsync(ct);
        return new SavedProgram(reader.GetGuid(0), name, source, reader.GetDateTime(1));
    }

    public async Task<bool> DeleteProgramAsync(Guid playerId, Guid programId, CancellationToken ct)
    {
        await using var conn = openConnection();
        await conn.OpenAsync(ct);
        await using var cmd = Command(conn, null, "DELETE FROM programs WHERE id = @program AND user_id = @id",
            ("program", programId), ("id", playerId));
        return await cmd.ExecuteNonQueryAsync(ct) > 0;
    }

    // ---------- внутреннее ----------
    private static async Task<PlayerState?> ReadState(DbConnection conn, DbTransaction? tx, Guid id, CancellationToken ct)
    {
        string username;
        int level, experience;
        await using (var cmd = Command(conn, tx,
                         "SELECT u.username, p.player_level, p.experience FROM users u " +
                         "JOIN player_profiles p ON p.user_id = u.id WHERE u.id = @id", ("id", id)))
        await using (var reader = await cmd.ExecuteReaderAsync(ct))
        {
            if (!await reader.ReadAsync(ct)) return null;
            username = reader.GetString(0);
            level = reader.GetInt32(1);
            experience = reader.GetInt32(2);
        }

        var progress = new Dictionary<string, MissionProgressRow>();
        await using (var cmd = Command(conn, tx,
                         "SELECT mission_id, completed, best_score, attempts FROM mission_progress WHERE user_id = @id", ("id", id)))
        await using (var reader = await cmd.ExecuteReaderAsync(ct))
            while (await reader.ReadAsync(ct))
                progress[reader.GetString(0)] = new MissionProgressRow(
                    reader.GetString(0), reader.GetBoolean(1), reader.GetInt32(2), reader.GetInt32(3));

        var achievements = await ReadStrings(conn, tx,
            "SELECT achievement_id FROM player_achievements WHERE user_id = @id", id, ct);
        var technologies = await ReadStrings(conn, tx,
            "SELECT technology_id FROM unlocked_technologies WHERE user_id = @id", id, ct);

        return new PlayerState(id, username, level, experience, progress, achievements, technologies);
    }

    private static async Task<HashSet<string>> ReadStrings(DbConnection conn, DbTransaction? tx, string sql, Guid id, CancellationToken ct)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        await using var cmd = Command(conn, tx, sql, ("id", id));
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct)) set.Add(reader.GetString(0));
        return set;
    }

    private static async Task Write(DbConnection conn, DbTransaction tx, Guid id, ProgressChanges c, CancellationToken ct)
    {
        if (c.Run is { } run)
            await Execute(conn, tx,
                "INSERT INTO program_runs (user_id, mission_id, status, commands, energy_spent, score) " +
                "VALUES (@id, @mission, @status, @commands, @energy, @score)", ct,
                ("id", id), ("mission", run.MissionId), ("status", run.Status),
                ("commands", run.Commands), ("energy", run.EnergySpent), ("score", run.Score));

        if (c.Mission is { } m)
            await Execute(conn, tx,
                "INSERT INTO mission_progress (user_id, mission_id, completed, best_score, attempts, completed_at) " +
                "VALUES (@id, @mission, @completed, @best, @attempts, CASE WHEN @completed THEN now() ELSE NULL END) " +
                "ON CONFLICT (user_id, mission_id) DO UPDATE SET completed = EXCLUDED.completed, " +
                "best_score = EXCLUDED.best_score, attempts = EXCLUDED.attempts, " +
                "completed_at = COALESCE(mission_progress.completed_at, EXCLUDED.completed_at)", ct,
                ("id", id), ("mission", m.MissionId), ("completed", m.Completed),
                ("best", m.BestScore), ("attempts", m.Attempts));

        if (c.Experience is { } xp && c.Level is { } level)
            await Execute(conn, tx,
                "UPDATE player_profiles SET experience = @xp, player_level = @level, updated_at = now() WHERE user_id = @id",
                ct, ("id", id), ("xp", xp), ("level", level));

        foreach (var achievement in c.Achievements)
            await Execute(conn, tx,
                "INSERT INTO player_achievements (user_id, achievement_id) VALUES (@id, @a) ON CONFLICT DO NOTHING",
                ct, ("id", id), ("a", achievement));

        if (c.Technology is { } tech)
            await Execute(conn, tx,
                "INSERT INTO unlocked_technologies (user_id, technology_id) VALUES (@id, @t) ON CONFLICT DO NOTHING",
                ct, ("id", id), ("t", tech));
    }

    private static async Task Execute(DbConnection conn, DbTransaction? tx, string sql, CancellationToken ct,
        params (string Name, object? Value)[] parameters)
    {
        await using var cmd = Command(conn, tx, sql, parameters);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    private static DbCommand Command(DbConnection conn, DbTransaction? tx, string sql,
        params (string Name, object? Value)[] parameters)
    {
        var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        cmd.Transaction = tx;
        foreach (var (name, value) in parameters)
        {
            var p = cmd.CreateParameter();
            p.ParameterName = name;
            p.Value = value ?? DBNull.Value;
            cmd.Parameters.Add(p);
        }
        return cmd;
    }
}
