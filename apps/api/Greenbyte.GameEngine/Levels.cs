using Greenbyte.Domain;

namespace Greenbyte.GameEngine;

public enum GoalKind { HarvestTotal, OrdersCompleted }

public sealed record Level(
    string Id,
    string Title,
    string Description,
    string StarterCode,
    GoalKind GoalKind,
    string GoalItem,
    int GoalTarget,
    string GoalText,
    int MaxCommands,
    int OptimalCommands,
    int OptimalEnergy,
    Func<World> CreateWorld)
{
    public int Progress(Simulation sim) => GoalKind switch
    {
        GoalKind.HarvestTotal => sim.World.HarvestedTotal.GetValueOrDefault(GoalItem),
        GoalKind.OrdersCompleted => sim.World.OrdersCompleted,
        _ => 0
    };
}

public static class Levels
{
    public const string FirstId = "level-01";
    public const string MillId = "level-02";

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
            GoalKind: GoalKind.HarvestTotal,
            GoalItem: "Wheat",
            GoalTarget: 2,
            GoalText: "Собрать 2 колоса пшеницы",
            MaxCommands: 500,
            OptimalCommands: 4,
            OptimalEnergy: 6,
            CreateWorld: CreateLevel01),

        new(
            Id: MillId,
            Title: "Первый заказ",
            Description:
                "Пришёл заказ: 2 муки. Цепочка: поле → робот → мельница → склад → заказ. " +
                "Собери пшеницу, переработай её на мельнице (2 пшеницы → 1 мука), " +
                "сдай муку на склад и выполни заказ.",
            StarterCode:
                "// Заказ: 2 Flour (мука). Пшеница → мельница (Process) → склад (Deposit) → Deliver.\n" +
                "// Мельница на клетке x=5, склад на клетке x=7. Робот стоит на x=0 лицом на восток.\n" +
                "Drone.MoveForward();\n" +
                "Drone.Harvest();\n" +
                "// TODO: собери остальные колосья, дойди до мельницы, Drone.Process(),\n" +
                "// затем дойди до склада: Drone.Deposit(); Drone.Deliver();\n",
            GoalKind: GoalKind.OrdersCompleted,
            GoalItem: "",
            GoalTarget: 1,
            GoalText: "Выполнить заказ: 2 муки",
            MaxCommands: 500,
            OptimalCommands: 15,
            OptimalEnergy: 21,
            CreateWorld: CreateLevel02)
    };

    public static IReadOnlyList<Level> List => All;

    public static Level? Find(string id) => All.FirstOrDefault(l => l.Id == id);

    private static void Ripe(World w, int x, int y, string crop = "Wheat") =>
        w.Cells[x, y].Plant = new Plant
        {
            Crop = crop, GrowthNeeded = Crops.All[crop].GrowthNeeded, Growth = Crops.All[crop].GrowthNeeded
        };

    private static World CreateLevel01()
    {
        var w = new World(8, 8);

        // ряд y=3: четыре созревших колоса, дальше камень
        for (var x = 1; x <= 4; x++) Ripe(w, x, 3);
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
        r.Inventory[Items.SeedOf("Wheat")] = 5;
        return w;
    }

    private static World CreateLevel02()
    {
        var w = new World(8, 8);

        // ряд y=2: поле → мельница (x=5) → склад (x=7)
        for (var x = 1; x <= 4; x++) Ripe(w, x, 2);
        w.Cells[5, 2].Structure = Structure.Mill;
        w.Cells[7, 2].Structure = Structure.Warehouse;
        w.Cells[0, 4].Structure = Structure.Charger;

        // ландшафт: вода, деревья, камень, разные почвы для экспериментов
        w.Cells[3, 4].Terrain = Terrain.Water;
        w.Cells[4, 4].Terrain = Terrain.Water;
        w.Cells[6, 0].Terrain = Terrain.Tree;
        w.Cells[1, 5].Terrain = Terrain.Tree;
        w.Cells[5, 6].Terrain = Terrain.Tree;
        w.Cells[2, 6].Terrain = Terrain.Rock;
        w.Cells[2, 5].Terrain = Terrain.Fertile;
        w.Cells[3, 5].Terrain = Terrain.Fertile;
        w.Cells[5, 5].Terrain = Terrain.Sand;
        w.Cells[6, 5].Terrain = Terrain.Sand;

        w.Orders.Add(new Order { Id = "order-1", Item = "Flour", Quantity = 2, RewardCredits = 40 });

        var r = w.Robot;
        r.X = 0;
        r.Y = 2;
        r.Facing = Facing.East;
        r.MaxEnergy = 50;
        r.Energy = 50;
        r.Inventory[Items.SeedOf("Wheat")] = 5;
        r.Inventory[Items.SeedOf("Carrot")] = 3;
        r.Inventory[Items.Fertilizer] = 2;
        return w;
    }
}
