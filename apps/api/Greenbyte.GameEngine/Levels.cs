using Greenbyte.Domain;

namespace Greenbyte.GameEngine;

public sealed record Level(
    string Id,
    string Title,
    string Description,
    string StarterCode,
    string GoalCrop,
    int GoalHarvest,
    int MaxCommands,
    int OptimalCommands,
    int OptimalEnergy,
    Func<World> CreateWorld);

public static class Levels
{
    public const string FirstId = "level-01";

    private static readonly Level[] All =
    {
        new(
            Id: FirstId,
            Title: "Первый урожай",
            Description:
                "Станция GREEN-01 пробуждается. Перед роботом BYTE растёт созревшая пшеница. " +
                "Подойди к растениям и собери 2 колоса. Каждая команда стоит энергии — " +
                "чем меньше действий, тем выше оценка.",
            StarterCode:
                "// Робот BYTE стоит лицом на восток.\n" +
                "Drone.MoveForward();\n" +
                "Drone.Harvest();\n" +
                "Drone.MoveForward();\n" +
                "Drone.Harvest();\n",
            GoalCrop: "Wheat",
            GoalHarvest: 2,
            MaxCommands: 500,
            OptimalCommands: 4,
            OptimalEnergy: 6,
            CreateWorld: CreateLevel01)
    };

    public static Level? Find(string id) => All.FirstOrDefault(l => l.Id == id);

    private static World CreateLevel01()
    {
        var w = new World(8, 8);

        // ряд y=3: четыре созревших колоса, дальше камень
        for (var x = 1; x <= 4; x++)
            w.Cells[x, 3].Plant = new Plant { Crop = "Wheat", GrowthNeeded = 4, Growth = 4 };
        w.Cells[5, 3].Terrain = Terrain.Rock;

        // декоративные препятствия и молодые растения
        w.Cells[6, 1].Terrain = Terrain.Rock;
        w.Cells[2, 6].Terrain = Terrain.Rock;
        w.Cells[3, 5].Plant = new Plant { Crop = "Wheat", GrowthNeeded = 4, Growth = 2 };
        w.Cells[4, 5].Plant = new Plant { Crop = "Wheat", GrowthNeeded = 4, Growth = 0 };

        var r = w.Robot;
        r.X = 0;
        r.Y = 3;
        r.Facing = Facing.East;
        r.MaxEnergy = 50;
        r.Energy = 50;
        r.Inventory[Items.Seeds] = 5;
        return w;
    }
}
