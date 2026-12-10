using Greenbyte.GameEngine;

namespace Greenbyte.Application.Players;

/// <summary>Опыт и уровни игрока.</summary>
public static class Progression
{
    public const int MaxLevel = 20;
    public const int XpPerExtraStar = 10;

    /// <summary>Накопленный опыт, с которого начинается уровень: 0, 100, 300, 600, 1000, …</summary>
    public static int XpForLevel(int level) => 100 * level * (level - 1) / 2;

    public static int LevelFor(int xp)
    {
        var level = 1;
        while (level < MaxLevel && xp >= XpForLevel(level + 1)) level++;
        return level;
    }

    /// <summary>1 очко технологий за каждый уровень выше первого.</summary>
    public static int TechPointsEarned(int level) => level - 1;

    public static int Stars(bool completed, int bestScore) =>
        !completed ? 0 : bestScore >= 95 ? 3 : bestScore >= 80 ? 2 : 1;

    /// <summary>
    /// Опыт за запуск. Первое выполнение: награда миссии + 10 за каждую звезду сверх первой.
    /// Повторное: 10 за каждую новую звезду. Без улучшения опыт не начисляется (нельзя «фармить» одну миссию).
    /// </summary>
    public static int XpForRun(Level level, MissionProgressRow? before, bool goalMet, int score)
    {
        if (!goalMet) return 0;
        var newStars = Stars(true, score);
        if (before is not { Completed: true })
            return level.Xp + XpPerExtraStar * (newStars - 1);

        var oldStars = Stars(true, before.BestScore);
        return newStars > oldStars ? XpPerExtraStar * (newStars - oldStars) : 0;
    }
}
