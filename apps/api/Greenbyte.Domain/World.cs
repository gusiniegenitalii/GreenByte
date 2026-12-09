namespace Greenbyte.Domain;

public enum Facing { North = 0, East = 1, South = 2, West = 3 }

/// <summary>Soil/Fertile/Sand — пахотные; Rock/Tree/Water — непроходимы.</summary>
public enum Terrain { Soil, Fertile, Sand, Rock, Tree, Water }

public enum Structure { None, Mill, Warehouse, Charger }

public static class Items
{
    public const string Fertilizer = "Fertilizer";

    public static string SeedOf(string crop) => crop + "Seed";
    public static bool IsSeed(string item) => item.EndsWith("Seed", StringComparison.Ordinal);

    /// <summary>Урожай и продукты переработки (то, что можно сдать на склад).</summary>
    public static bool IsGoods(string item) => !IsSeed(item) && item != Fertilizer;
}

public sealed class Plant
{
    public required string Crop { get; init; }
    public int GrowthNeeded { get; init; } = 4;
    public int Growth { get; set; }
    public int WaterLeft { get; set; }
    public bool Fertilized { get; set; }
    /// <summary>Политое, пока ещё не созревшее (для целей «ухаживать за ростками»).</summary>
    public bool WateredUnripe { get; set; }

    /// <summary>0 — семя, 1 — росток, 2 — созрело.</summary>
    public int Stage => Growth >= GrowthNeeded ? 2 : Growth >= GrowthNeeded / 2 ? 1 : 0;
}

public sealed class Cell
{
    public Terrain Terrain { get; set; } = Terrain.Soil;
    public Structure Structure { get; set; } = Structure.None;
    public Plant? Plant { get; set; }

    public bool IsPassable => Terrain is not (Terrain.Rock or Terrain.Tree or Terrain.Water);
    public bool IsArable => Terrain is Terrain.Soil or Terrain.Fertile or Terrain.Sand;
}

public sealed class Robot
{
    public int X { get; set; }
    public int Y { get; set; }
    public Facing Facing { get; set; } = Facing.East;
    public int Energy { get; set; }
    public int MaxEnergy { get; set; }
    public Dictionary<string, int> Inventory { get; } = new();
}

public sealed class Order
{
    public required string Id { get; init; }
    public required string Item { get; init; }
    public required int Quantity { get; init; }
    public required int RewardCredits { get; init; }
    public bool Done { get; set; }
}

public sealed class World
{
    public World(int width, int height)
    {
        Width = width;
        Height = height;
        Cells = new Cell[width, height];
        for (var x = 0; x < width; x++)
            for (var y = 0; y < height; y++)
                Cells[x, y] = new Cell();
    }

    public int Width { get; }
    public int Height { get; }
    public Cell[,] Cells { get; }
    public Robot Robot { get; } = new();
    public int Tick { get; set; }

    public Dictionary<string, int> Warehouse { get; } = new();
    public int Credits { get; set; }
    public List<Order> Orders { get; } = new();

    // накопительная статистика для целей миссий
    public Dictionary<string, int> HarvestedTotal { get; } = new();
    public int OrdersCompleted { get; set; }
    public int Uprooted { get; set; }
    public Dictionary<string, int> PlantedTotal { get; } = new();

    public bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;

    public WorldSnapshot ToSnapshot()
    {
        var cells = new List<CellSnapshot>(Width * Height);
        for (var y = 0; y < Height; y++)
            for (var x = 0; x < Width; x++)
            {
                var c = Cells[x, y];
                cells.Add(new CellSnapshot(x, y, c.Terrain, c.Structure,
                    c.Plant is null ? null : new PlantSnapshot(c.Plant.Crop, c.Plant.Stage)));
            }

        var r = Robot;
        return new WorldSnapshot(Width, Height, Tick, cells,
            new RobotSnapshot(r.X, r.Y, r.Facing, r.Energy, r.MaxEnergy, new Dictionary<string, int>(r.Inventory)),
            new Dictionary<string, int>(Warehouse),
            Credits,
            Orders.Select(o => new OrderSnapshot(o.Id, o.Item, o.Quantity, o.RewardCredits, o.Done)).ToList());
    }
}
