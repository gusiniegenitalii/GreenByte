using System.Security.Cryptography;
using System.Text;
using Greenbyte.Compiler;
using Greenbyte.GameEngine;

namespace Greenbyte.Application.Players;

/// <summary>Гостевые аккаунты, прогресс, опыт, достижения, технологии и библиотека программ.</summary>
public sealed class PlayerService(IPlayerStore store)
{
    public const int MaxPrograms = 50;
    public const int MaxProgramNameLength = 100;

    // ---------- аккаунты ----------
    /// <summary>Создаёт гостя. Токен показывается один раз; в хранилище попадает только его SHA-256.</summary>
    public async Task<(PlayerAccount Account, string Token)> RegisterGuestAsync(CancellationToken ct)
    {
        var token = Base64Url(RandomNumberGenerator.GetBytes(32));
        var account = await store.CreateGuestAsync(Hash(token), ct);
        return (account, token);
    }

    public static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token))).ToLowerInvariant();

    /// <summary>Provided=false — заголовка нет (анонимный запуск); Provided=true и Id=null — токен неверный.</summary>
    public async Task<(bool Provided, Guid? Id)> AuthenticateAsync(string? authorizationHeader, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(authorizationHeader)) return (false, null);

        const string prefix = "Bearer ";
        if (!authorizationHeader.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return (true, null);
        var token = authorizationHeader[prefix.Length..].Trim();
        if (token.Length == 0 || token.Length > 200) return (true, null);

        return (true, await store.FindByTokenHashAsync(Hash(token), ct));
    }

    // ---------- состояние ----------
    public async Task<MeResponse?> GetMeAsync(Guid playerId, CancellationToken ct)
    {
        var s = await store.GetStateAsync(playerId, ct);
        if (s is null) return null;

        var progress = s.Progress.Values
            .Select(p => new MissionProgressView(p.MissionId, p.Completed, p.BestScore,
                Progression.Stars(p.Completed, p.BestScore), p.Attempts))
            .OrderBy(p => p.MissionId, StringComparer.Ordinal).ToList();
        var achievements = Achievements.All.Where(a => s.Achievements.Contains(a.Id))
            .Select(a => new AchievementView(a.Id, a.Title, a.Description)).ToList();

        return new MeResponse(Profile(s.Username, s.Level, s.Experience, s.Technologies), progress, achievements,
            s.Technologies.OrderBy(t => t, StringComparer.Ordinal).ToList());
    }

    /// <summary>Последовательность обучения: миссия открыта, если выполнена предыдущая в списке (или она сама: курс пополняется).</summary>
    public async Task<bool> IsMissionUnlockedAsync(Guid playerId, string levelId, CancellationToken ct)
    {
        var index = Levels.List.ToList().FindIndex(l => l.Id == levelId);
        if (index <= 0) return index == 0;

        var s = await store.GetStateAsync(playerId, ct);
        if (s is null) return false;
        bool Done(string id) => s.Progress.TryGetValue(id, out var p) && p.Completed;
        return Done(levelId) || Done(Levels.List[index - 1].Id);
    }

    // ---------- запись результата запуска ----------
    public Task<ProgressUpdate?> RecordRunAsync(Guid playerId, Level level, RunResponse response, CancellationToken ct) =>
        store.UpdateAsync(playerId, state => Decide(state, level, response), ct);

    private static (ProgressChanges, ProgressUpdate) Decide(PlayerState state, Level level, RunResponse r)
    {
        var executed = r.Status != "compile_error";
        var ev = r.Evaluation;
        var goalMet = ev?.GoalMet == true;
        var score = goalMet ? ev!.Score : 0;

        state.Progress.TryGetValue(level.Id, out var before);
        var wasCompleted = before?.Completed ?? false;

        var mission = new MissionProgressRow(
            level.Id,
            Completed: wasCompleted || goalMet,
            BestScore: Math.Max(before?.BestScore ?? 0, score),
            Attempts: (before?.Attempts ?? 0) + (executed ? 1 : 0));

        var xp = Progression.XpForRun(level, before, goalMet, score);
        var experience = state.Experience + xp;
        var newLevel = Progression.LevelFor(experience);

        var progress = new Dictionary<string, MissionProgressRow>(state.Progress) { [level.Id] = mission };
        var facts = new RunFacts(
            HadUproot: r.Events.Any(e => e.Type == "uproot"),
            GoalMet: goalMet,
            HiddenTests: level.Variants.Count,
            AllVariantsPassed: ev?.Variants.All(v => v.Passed) ?? false);

        var newAchievements = Achievements.Satisfied(progress, facts)
            .Where(id => !state.Achievements.Contains(id)).Distinct().ToList();

        Level? next = null;
        if (goalMet && !wasCompleted)
        {
            var i = Levels.List.ToList().FindIndex(l => l.Id == level.Id);
            if (i >= 0 && i + 1 < Levels.List.Count) next = Levels.List[i + 1];
        }

        var changes = new ProgressChanges
        {
            Run = new RunRecord(level.Id, r.Status, ev?.Commands ?? 0, ev?.EnergySpent ?? 0, ev?.Score),
            Mission = mission,
            Experience = experience,
            Level = newLevel,
            Achievements = newAchievements
        };

        var update = new ProgressUpdate(
            xp, newLevel > state.Level,
            Profile(state.Username, newLevel, experience, state.Technologies),
            new MissionProgressView(level.Id, mission.Completed, mission.BestScore,
                Progression.Stars(mission.Completed, mission.BestScore), mission.Attempts),
            Achievements.All.Where(a => newAchievements.Contains(a.Id))
                .Select(a => new AchievementView(a.Id, a.Title, a.Description)).ToList(),
            next?.Id, next?.Title);

        return (changes, update);
    }

    // ---------- технологии ----------
    public Task<TechUnlockResult?> UnlockTechnologyAsync(Guid playerId, string techId, CancellationToken ct) =>
        store.UpdateAsync(playerId, state =>
        {
            var error = TechTree.Validate(state, techId);
            if (error != TechUnlockError.None)
                return (ProgressChanges.None, new TechUnlockResult(error, null, state.Technologies.OrderBy(t => t).ToList()));

            var techs = state.Technologies.Append(techId).OrderBy(t => t, StringComparer.Ordinal).ToList();
            return (new ProgressChanges { Technology = techId },
                new TechUnlockResult(TechUnlockError.None, Profile(state.Username, state.Level, state.Experience, techs), techs));
        }, ct);

    public static IReadOnlyList<TechnologyView> TechnologyCatalog() =>
        TechTree.All.Select(t => new TechnologyView(t.Id, t.Branch, t.Title, t.Description, t.Cost, t.Requires, t.Effects)).ToList();

    public static IReadOnlyList<AchievementView> AchievementCatalog() =>
        Achievements.All.Select(a => new AchievementView(a.Id, a.Title, a.Description)).ToList();

    // ---------- библиотека программ ----------
    public Task<IReadOnlyList<SavedProgram>> ListProgramsAsync(Guid playerId, CancellationToken ct) =>
        store.ListProgramsAsync(playerId, ct);

    public async Task<SavedProgram> SaveProgramAsync(Guid playerId, string? name, string? source, CancellationToken ct)
    {
        name = name?.Trim() ?? "";
        if (name.Length == 0 || name.Length > MaxProgramNameLength)
            throw new ProgramValidationException($"Имя программы — от 1 до {MaxProgramNameLength} символов.");
        if (source is null || source.Length > CompilerService.MaxCodeLength)
            throw new ProgramValidationException($"Программа слишком длинная (максимум {CompilerService.MaxCodeLength} символов).");

        var existing = await store.ListProgramsAsync(playerId, ct);
        if (existing.Count >= MaxPrograms && existing.All(p => p.Name != name))
            throw new ProgramValidationException($"Слишком много программ (максимум {MaxPrograms}). Удали ненужные.");

        return await store.UpsertProgramAsync(playerId, name, source, ct);
    }

    public Task<bool> DeleteProgramAsync(Guid playerId, Guid programId, CancellationToken ct) =>
        store.DeleteProgramAsync(playerId, programId, ct);

    // ---------- вспомогательное ----------
    private static ProfileView Profile(string username, int level, int xp, IEnumerable<string> techs)
    {
        var max = level >= Progression.MaxLevel;
        return new ProfileView(username, level, xp, Progression.XpForLevel(level),
            max ? Progression.XpForLevel(level) : Progression.XpForLevel(level + 1),
            TechTree.PointsAvailable(level, techs), max);
    }

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
