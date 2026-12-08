using System.Data.Common;
using System.Reflection;
using Microsoft.Extensions.Logging;

namespace Greenbyte.Infrastructure;

/// <summary>
/// Применяет вшитые SQL-миграции (migrations/NNNN_name.sql) по порядку имён.
/// Каждая миграция — в своей транзакции; применённые версии хранятся в schema_migrations.
/// Параллельный запуск нескольких экземпляров API защищён advisory lock.
/// </summary>
public sealed class MigrationRunner(Func<DbConnection> openConnection, ILogger<MigrationRunner> logger)
{
    private const long LockKey = 727274; // произвольная константа проекта

    public async Task<int> MigrateAsync(CancellationToken ct = default)
    {
        await using var conn = openConnection();
        await conn.OpenAsync(ct);

        await Exec(conn, $"SELECT pg_advisory_lock({LockKey})", ct);
        try
        {
            await Exec(conn,
                "CREATE TABLE IF NOT EXISTS schema_migrations (version text PRIMARY KEY, applied_at timestamptz NOT NULL DEFAULT now())", ct);

            var applied = await ReadApplied(conn, ct);
            var applyCount = 0;

            foreach (var (name, sql) in LoadMigrations())
            {
                if (applied.Contains(name)) continue;

                await using var tx = await conn.BeginTransactionAsync(ct);
                await using (var cmd = conn.CreateCommand())
                {
                    cmd.Transaction = tx;
                    cmd.CommandText = sql;
                    await cmd.ExecuteNonQueryAsync(ct);
                }
                await using (var cmd = conn.CreateCommand())
                {
                    cmd.Transaction = tx;
                    cmd.CommandText = "INSERT INTO schema_migrations (version) VALUES (@v)";
                    var p = cmd.CreateParameter();
                    p.ParameterName = "v";
                    p.Value = name;
                    cmd.Parameters.Add(p);
                    await cmd.ExecuteNonQueryAsync(ct);
                }
                await tx.CommitAsync(ct);

                logger.LogInformation("Applied migration {Migration}", name);
                applyCount++;
            }

            return applyCount;
        }
        finally
        {
            await Exec(conn, $"SELECT pg_advisory_unlock({LockKey})", CancellationToken.None);
        }
    }

    public static IReadOnlyList<(string Name, string Sql)> LoadMigrations()
    {
        var asm = typeof(MigrationRunner).Assembly;
        return asm.GetManifestResourceNames()
            .Where(n => n.StartsWith("migrations/", StringComparison.Ordinal) && n.EndsWith(".sql", StringComparison.Ordinal))
            .OrderBy(n => n, StringComparer.Ordinal)
            .Select(n =>
            {
                using var stream = asm.GetManifestResourceStream(n)!;
                using var reader = new StreamReader(stream);
                return (Path.GetFileNameWithoutExtension(n), reader.ReadToEnd());
            })
            .ToList();
    }

    private static async Task<HashSet<string>> ReadApplied(DbConnection conn, CancellationToken ct)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT version FROM schema_migrations";
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct)) set.Add(reader.GetString(0));
        return set;
    }

    private static async Task Exec(DbConnection conn, string sql, CancellationToken ct)
    {
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        await cmd.ExecuteNonQueryAsync(ct);
    }
}
