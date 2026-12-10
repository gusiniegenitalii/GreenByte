namespace Greenbyte.Application.Players;

/// <summary>
/// Хранилище игроков. Вся игровая логика (опыт, уровни, достижения) живёт в PlayerService;
/// хранилище отвечает только за атомарность: UpdateAsync блокирует игрока, читает состояние,
/// вызывает decide и записывает изменения в одной транзакции (защита от гонки двух запусков).
/// </summary>
public interface IPlayerStore
{
    Task<PlayerAccount> CreateGuestAsync(string tokenHash, CancellationToken ct);
    Task<Guid?> FindByTokenHashAsync(string tokenHash, CancellationToken ct);
    Task<PlayerState?> GetStateAsync(Guid playerId, CancellationToken ct);

    /// <summary>null, если игрока нет.</summary>
    Task<T?> UpdateAsync<T>(Guid playerId, Func<PlayerState, (ProgressChanges Changes, T Result)> decide,
        CancellationToken ct) where T : class;

    Task<IReadOnlyList<SavedProgram>> ListProgramsAsync(Guid playerId, CancellationToken ct);
    Task<SavedProgram> UpsertProgramAsync(Guid playerId, string name, string source, CancellationToken ct);
    Task<bool> DeleteProgramAsync(Guid playerId, Guid programId, CancellationToken ct);
}
