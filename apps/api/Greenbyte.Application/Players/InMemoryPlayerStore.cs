namespace Greenbyte.Application.Players;

/// <summary>Хранилище в памяти: для разработки без БД и для тестов. Данные теряются при перезапуске.</summary>
public sealed class InMemoryPlayerStore : IPlayerStore
{
    private sealed class Record
    {
        public required Guid Id { get; init; }
        public required string Username { get; init; }
        public required string TokenHash { get; init; }
        public int Level { get; set; } = 1;
        public int Experience { get; set; }
        public Dictionary<string, MissionProgressRow> Progress { get; } = new();
        public HashSet<string> Achievements { get; } = new();
        public HashSet<string> Technologies { get; } = new();
        public List<SavedProgram> Programs { get; } = new();
        public List<RunRecord> Runs { get; } = new();
    }

    private readonly object _gate = new();
    private readonly Dictionary<Guid, Record> _players = new();

    public Task<PlayerAccount> CreateGuestAsync(string tokenHash, CancellationToken ct)
    {
        lock (_gate)
        {
            var id = Guid.NewGuid();
            var username = "guest-" + id.ToString("N")[..8];
            _players[id] = new Record { Id = id, Username = username, TokenHash = tokenHash };
            return Task.FromResult(new PlayerAccount(id, username));
        }
    }

    public Task<Guid?> FindByTokenHashAsync(string tokenHash, CancellationToken ct)
    {
        lock (_gate)
            return Task.FromResult(_players.Values.FirstOrDefault(p => p.TokenHash == tokenHash)?.Id as Guid?);
    }

    public Task<PlayerState?> GetStateAsync(Guid playerId, CancellationToken ct)
    {
        lock (_gate)
            return Task.FromResult(_players.TryGetValue(playerId, out var r) ? Snapshot(r) : null);
    }

    public Task<T?> UpdateAsync<T>(Guid playerId, Func<PlayerState, (ProgressChanges Changes, T Result)> decide,
        CancellationToken ct) where T : class
    {
        lock (_gate)
        {
            if (!_players.TryGetValue(playerId, out var r)) return Task.FromResult<T?>(null);

            var (c, result) = decide(Snapshot(r));
            if (c.Run is not null) r.Runs.Add(c.Run);
            if (c.Mission is not null) r.Progress[c.Mission.MissionId] = c.Mission;
            if (c.Experience is { } xp) r.Experience = xp;
            if (c.Level is { } lvl) r.Level = lvl;
            foreach (var a in c.Achievements) r.Achievements.Add(a);
            if (c.Technology is not null) r.Technologies.Add(c.Technology);
            return Task.FromResult<T?>(result);
        }
    }

    public Task<IReadOnlyList<SavedProgram>> ListProgramsAsync(Guid playerId, CancellationToken ct)
    {
        lock (_gate)
            return Task.FromResult<IReadOnlyList<SavedProgram>>(
                _players.TryGetValue(playerId, out var r)
                    ? r.Programs.OrderByDescending(p => p.UpdatedAt).ToList()
                    : new List<SavedProgram>());
    }

    public Task<SavedProgram> UpsertProgramAsync(Guid playerId, string name, string source, CancellationToken ct)
    {
        lock (_gate)
        {
            var r = _players[playerId];
            var index = r.Programs.FindIndex(p => p.Name == name);
            var saved = new SavedProgram(index >= 0 ? r.Programs[index].Id : Guid.NewGuid(), name, source, DateTime.UtcNow);
            if (index >= 0) r.Programs[index] = saved; else r.Programs.Add(saved);
            return Task.FromResult(saved);
        }
    }

    public Task<bool> DeleteProgramAsync(Guid playerId, Guid programId, CancellationToken ct)
    {
        lock (_gate)
            return Task.FromResult(_players.TryGetValue(playerId, out var r) && r.Programs.RemoveAll(p => p.Id == programId) > 0);
    }

    /// <summary>Для тестов: сохранённые записи о запусках.</summary>
    public IReadOnlyList<RunRecord> RunsOf(Guid playerId)
    {
        lock (_gate) return _players[playerId].Runs.ToList();
    }

    private static PlayerState Snapshot(Record r) => new(
        r.Id, r.Username, r.Level, r.Experience,
        new Dictionary<string, MissionProgressRow>(r.Progress),
        new HashSet<string>(r.Achievements), new HashSet<string>(r.Technologies));
}
