namespace Greenbyte.GameEngine;

/// <summary>Стартовые значения энергии (ТЗ, п. 2.3) — для последующей балансировки.</summary>
public static class EnergyCosts
{
    public const int Move = 1;
    public const int Harvest = 2;
    public const int Plant = 2;
    public const int Water = 1;
    public const int Fertilize = 3;
    public const int Scan = 1;
    public const int Deposit = 1;
    public const int Deliver = 1;
    public const int Process = 2;
}

/// <summary>Культура: тиков полива до созревания и урожай с клетки (+1 на плодородной почве).</summary>
public sealed record CropDef(string Name, int GrowthNeeded, int Yield);

/// <summary>Рецепт переработки на мельнице.</summary>
public sealed record Recipe(string Input, int InputQty, string Output, int OutputQty);

public static class Crops
{
    public static readonly IReadOnlyDictionary<string, CropDef> All = new CropDef[]
    {
        new("Wheat", 4, 1),
        new("Carrot", 3, 1),
        new("Potato", 5, 2),
        new("Corn", 6, 2),
        new("Pumpkin", 8, 3)
    }.ToDictionary(c => c.Name);

    /// <summary>Сколько тиков растение растёт после одного полива (на песке — вдвое меньше).</summary>
    public const int WaterDuration = 4;

    public static readonly IReadOnlyList<Recipe> Recipes = new Recipe[]
    {
        new("Wheat", 2, "Flour", 1),
        new("Corn", 2, "Cornmeal", 1)
    };
}
