using Greenbyte.GameEngine;

namespace Greenbyte.Application.Players;

public sealed record AchievementDef(string Id, string Title, string Description);

/// <summary>Факты о только что выполненном запуске (достижения зависят и от прогресса, и от запуска).</summary>
public sealed record RunFacts(bool HadUproot, bool GoalMet, int HiddenTests, bool AllVariantsPassed);

public static class Achievements
{
    public static readonly IReadOnlyList<AchievementDef> All = new AchievementDef[]
    {
        new("first-mission", "Первые шаги", "Выполни первую миссию."),
        new("stage-1-complete", "Станция проснулась", "Пройди все миссии этапа «Первые команды»."),
        new("stage-2-complete", "Мастер условий", "Пройди все миссии этапа «Условия»."),
        new("stage-3-complete", "Покоритель циклов", "Пройди все миссии этапа «Циклы»."),
        new("stage-4-complete", "Хозяин данных", "Пройди все миссии этапа «Данные»."),
        new("stage-5-complete", "Архитектор методов", "Пройди все миссии этапа «Методы»."),
        new("perfect", "Безупречно", "Набери 100 баллов в любой миссии."),
        new("three-stars-5", "Звёздный огород", "Получи три звезды в пяти миссиях."),
        new("oops", "Ой, росток!", "Случайно вырви росток командой Harvest()."),
        new("bugfixer", "Охотник за багами", "Исправь ошибки в миссии «Найди ошибку»."),
        new("farm-to-table", "От поля до заказа", "Выполни свой первый заказ."),
        new("universal", "Универсал", "Пройди миссию как минимум с тремя скрытыми полями — на всех."),
        new("persistent", "Упорство", "Запусти одну миссию 10 раз."),
        new("all-missions", "Хозяин GREEN-01", "Выполни все миссии.")
    };

    /// <summary>Идентификаторы достижений, условия которых выполнены в данный момент.</summary>
    public static IEnumerable<string> Satisfied(IReadOnlyDictionary<string, MissionProgressRow> progress, RunFacts run)
    {
        bool Done(string id) => progress.TryGetValue(id, out var p) && p.Completed;

        if (progress.Values.Any(p => p.Completed)) yield return "first-mission";

        foreach (var stage in Levels.List.Select(l => l.Stage).Distinct())
            if (Levels.List.Where(l => l.Stage == stage).All(l => Done(l.Id)))
                yield return $"stage-{stage}-complete";

        if (progress.Values.Any(p => p.Completed && p.BestScore >= 100)) yield return "perfect";
        if (progress.Values.Count(p => p.Completed && Progression.Stars(true, p.BestScore) == 3) >= 5) yield return "three-stars-5";
        if (run.HadUproot) yield return "oops";
        if (Done("level-06")) yield return "bugfixer";
        if (Done("level-02")) yield return "farm-to-table";
        if (run.GoalMet && run.HiddenTests >= 3 && run.AllVariantsPassed) yield return "universal";
        if (progress.Values.Any(p => p.Attempts >= 10)) yield return "persistent";
        if (Levels.List.All(l => Done(l.Id))) yield return "all-missions";
    }
}
