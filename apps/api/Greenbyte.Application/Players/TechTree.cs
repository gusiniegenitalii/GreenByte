namespace Greenbyte.Application.Players;

public sealed record TechDef(string Id, string Branch, string Title, string Description, int Cost,
    string? Requires, IReadOnlyList<string> Effects);

/// <summary>
/// Дерево технологий: 5 веток (ТЗ, раздел 4) по три ступени. Покупается за очки технологий
/// (1 очко за уровень игрока), каждая ступень требует предыдущую в своей ветке.
/// Эффекты — декларативные флаги (crop:/api:/structure:/robot:); игровые миссии пока идут на фиксированных
/// картах, поэтому флаги начнут влиять на игру в свободном режиме фермы (следующие фазы).
/// </summary>
public static class TechTree
{
    public static readonly IReadOnlyList<TechDef> All = new TechDef[]
    {
        new("agro-carrot", "agriculture", "Морковь", "Быстрорастущая культура.", 1, null, new[] { "crop:Carrot" }),
        new("agro-potato", "agriculture", "Картофель", "Урожайная культура.", 1, "agro-carrot", new[] { "crop:Potato" }),
        new("agro-corn", "agriculture", "Кукуруза и тыква", "Дорогие культуры с большим урожаем.", 2, "agro-potato", new[] { "crop:Corn", "crop:Pumpkin" }),

        new("rob-scanner", "robotics", "Сканер", "Осмотр клетки командой Scan().", 1, null, new[] { "api:Scan" }),
        new("rob-fertilizer", "robotics", "Распылитель", "Внесение удобрений командой Fertilize().", 1, "rob-scanner", new[] { "api:Fertilize" }),
        new("rob-chassis", "robotics", "Усиленное шасси", "Больше места в инвентаре.", 2, "rob-fertilizer", new[] { "robot:inventory+10" }),

        new("prog-conditions", "programming", "Условия", "Конструкции if и else в игровых скриптах.", 1, null, new[] { "lang:conditions" }),
        new("prog-loops", "programming", "Циклы", "Конструкции for и while.", 1, "prog-conditions", new[] { "lang:loops" }),
        new("prog-methods", "programming", "Методы", "Свои методы, параметры и return.", 2, "prog-loops", new[] { "lang:methods" }),

        new("auto-mill", "automation", "Мельница", "Переработка зерна.", 1, null, new[] { "structure:Mill" }),
        new("auto-warehouse", "automation", "Склад", "Хранение урожая и продуктов.", 1, "auto-mill", new[] { "structure:Warehouse" }),
        new("auto-orders", "automation", "Заказы", "Приём заказов с наградой.", 2, "auto-warehouse", new[] { "feature:orders" }),

        new("energy-battery-1", "energy", "Аккумулятор I", "Ёмкость батареи робота +10.", 1, null, new[] { "robot:max-energy+10" }),
        new("energy-battery-2", "energy", "Аккумулятор II", "Ёмкость батареи робота ещё +10.", 1, "energy-battery-1", new[] { "robot:max-energy+10" }),
        new("energy-charger", "energy", "Зарядная станция", "Установка зарядных станций на поле.", 2, "energy-battery-2", new[] { "structure:Charger" })
    };

    public static TechDef? Find(string id) => All.FirstOrDefault(t => t.Id == id);

    public static int PointsAvailable(int level, IEnumerable<string> unlocked) =>
        Progression.TechPointsEarned(level) - unlocked.Sum(id => Find(id)?.Cost ?? 0);

    public static TechUnlockError Validate(PlayerState state, string techId)
    {
        var tech = Find(techId);
        if (tech is null) return TechUnlockError.Unknown;
        if (state.Technologies.Contains(techId)) return TechUnlockError.AlreadyUnlocked;
        if (tech.Requires is not null && !state.Technologies.Contains(tech.Requires)) return TechUnlockError.PrerequisiteMissing;
        if (PointsAvailable(state.Level, state.Technologies) < tech.Cost) return TechUnlockError.NotEnoughPoints;
        return TechUnlockError.None;
    }
}
