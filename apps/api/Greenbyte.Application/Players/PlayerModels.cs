namespace Greenbyte.Application.Players;

public sealed record PlayerAccount(Guid Id, string Username);

public sealed record MissionProgressRow(string MissionId, bool Completed, int BestScore, int Attempts);

/// <summary>Состояние игрока, прочитанное из хранилища.</summary>
public sealed record PlayerState(
    Guid Id,
    string Username,
    int Level,
    int Experience,
    IReadOnlyDictionary<string, MissionProgressRow> Progress,
    IReadOnlySet<string> Achievements,
    IReadOnlySet<string> Technologies);

public sealed record RunRecord(string MissionId, string Status, int Commands, int EnergySpent, int? Score);

/// <summary>Что нужно записать после решения. Применяется хранилищем атомарно.</summary>
public sealed record ProgressChanges
{
    public RunRecord? Run { get; init; }
    public MissionProgressRow? Mission { get; init; }
    public int? Experience { get; init; }
    public int? Level { get; init; }
    public IReadOnlyList<string> Achievements { get; init; } = Array.Empty<string>();
    public string? Technology { get; init; }

    public static readonly ProgressChanges None = new();
}

public sealed record SavedProgram(Guid Id, string Name, string Source, DateTime UpdatedAt);

// ---- то, что уходит клиенту ----
public sealed record MissionProgressView(string MissionId, bool Completed, int BestScore, int Stars, int Attempts);
public sealed record AchievementView(string Id, string Title, string Description);

public sealed record ProfileView(
    string Username, int Level, int Experience, int XpForCurrentLevel, int XpForNextLevel,
    int TechPointsAvailable, bool MaxLevel);

public sealed record MeResponse(
    ProfileView Profile,
    IReadOnlyList<MissionProgressView> Progress,
    IReadOnlyList<AchievementView> Achievements,
    IReadOnlyList<string> Technologies);

/// <summary>Итог засчитанного запуска: опыт, уровень, достижения, открытая миссия.</summary>
public sealed record ProgressUpdate(
    int XpGained, bool LevelUp, ProfileView Profile, MissionProgressView Mission,
    IReadOnlyList<AchievementView> NewAchievements,
    string? UnlockedMissionId, string? UnlockedMissionTitle);

public sealed record TechnologyView(
    string Id, string Branch, string Title, string Description, int Cost,
    string? Requires, IReadOnlyList<string> Effects);

public enum TechUnlockError { None, Unknown, AlreadyUnlocked, PrerequisiteMissing, NotEnoughPoints }
public sealed record TechUnlockResult(TechUnlockError Error, ProfileView? Profile, IReadOnlyList<string> Technologies);

public sealed class ProgramValidationException(string message) : Exception(message);
