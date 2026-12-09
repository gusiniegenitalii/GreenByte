using Greenbyte.Domain;

namespace Greenbyte.GameEngine;

public sealed record DialogLine(string Speaker, string Text);

/// <summary>Карточка «новая конструкция C#»: объяснение + короткий пример.</summary>
public sealed record Concept(string Title, string Text, string Example);

/// <summary>Скрытый тестовый вариант поля: нужен для оценки универсальности алгоритма.</summary>
public sealed record Variant(string Name, Func<World> Create);

public sealed record Level
{
    public required string Id { get; init; }
    public required string Title { get; init; }
    public required string Description { get; init; }
    public required string StarterCode { get; init; }
    public required Goal Goal { get; init; }
    public required Func<World> CreateWorld { get; init; }

    /// <summary>1–8, этап образовательной программы (ТЗ, раздел 3).</summary>
    public required int Stage { get; init; }
    /// <summary>1 — лёгкая, 2 — средняя, 3 — сложная.</summary>
    public required int Difficulty { get; init; }
    public required int Xp { get; init; }
    public required int OptimalCommands { get; init; }
    public required int OptimalEnergy { get; init; }
    public required IReadOnlyList<DialogLine> Dialog { get; init; }
    public required IReadOnlyList<string> Hints { get; init; }
    public Concept? Concept { get; init; }
    public IReadOnlyList<Variant> Variants { get; init; } = Array.Empty<Variant>();
    public int MaxCommands { get; init; } = 500;
}

public static class Stages
{
    public static readonly IReadOnlyDictionary<int, string> Titles = new Dictionary<int, string>
    {
        [1] = "Первые команды", [2] = "Условия", [3] = "Циклы", [4] = "Данные",
        [5] = "Методы", [6] = "ООП", [7] = "Продвинутый C#", [8] = "Инженер станции"
    };
}

public static class Levels
{
    public const string FirstId = "level-01";
    public const string MillId = "level-02";

    /// <summary>Миссии в порядке прохождения; следующая открывается после выполнения предыдущей.</summary>
    public static IReadOnlyList<Level> List { get; } = Missions.All;

    public static Level? Find(string id) => List.FirstOrDefault(l => l.Id == id);
}
