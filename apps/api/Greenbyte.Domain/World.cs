namespace Greenbyte.Domain;

public enum Facing { North = 0, East = 1, South = 2, West = 3 }
public enum Terrain { Soil, Rock }

public static class Items
{
    public const string Seeds = "Seeds";
}

public sealed class Plant
{
    public required string Crop { get; init; }
    public int GrowthNeeded { get; init; } = 4;
    public int Growth { get; set; }
    public int WaterLeft { get; set; }

    /// <summary>0 — семя, 1 — росток, 2 — созрело.</summary>
    public int Stage => Growth >= GrowthNeeded ? 2 : Growth >= GrowthNeeded / 2 ? 1 : 0;
}

public sealed class Cell
{
    public Terrain Terrain { get; set; } = Terrain.Soil;
    public Plant? Plant { get; set; }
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

    public bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;

    public WorldSnapshot ToSnapshot()
    {
        var cells = new List<CellSnapshot>(Width * Height);
        for (var y = 0; y < Height; y++)
            for (var x = 0; x < Width; x++)
            {
                var c = Cells[x, y];
                cells.Add(new CellSnapshot(x, y, c.Terrain,
                    c.Plant is null ? null : new PlantSnapshot(c.Plant.Crop, c.Plant.Stage)));
            }

        var r = Robot;
        return new WorldSnapshot(Width, Height, Tick, cells,
            new RobotSnapshot(r.X, r.Y, r.Facing, r.Energy, r.MaxEnergy,
                new Dictionary<string, int>(r.Inventory)));
    }
}
