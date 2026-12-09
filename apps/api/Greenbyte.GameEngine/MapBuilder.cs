using Greenbyte.Domain;

namespace Greenbyte.GameEngine;

public sealed record MapOptions(
    int Energy = 50,
    int MaxEnergy = 0,
    IReadOnlyDictionary<string, int>? Items = null,
    IReadOnlyList<Order>? Orders = null);

/// <summary>
/// Строит мир из ASCII-карты. Строка = ряд (y сверху вниз), символ = клетка (x слева направо).
/// <code>
///  . почва   f плодородная   s песок   # камень   T дерево   ~ вода
///  M мельница   H склад   E зарядная станция
///  W C P K U — созревшие пшеница/морковь/картофель/кукуруза/тыква
///  w c p k u — те же культуры, стадия «росток»      ; — росток пшеницы стадии «семя»
///  &gt; &lt; ^ v — робот (направление взгляда)     ] — робот на зарядной станции, лицом на восток
/// </code>
/// </summary>
public static class MapBuilder
{
    private static readonly Dictionary<char, string> RipeCrops = new()
    {
        ['W'] = "Wheat", ['C'] = "Carrot", ['P'] = "Potato", ['K'] = "Corn", ['U'] = "Pumpkin"
    };

    public static World Build(string[] rows, MapOptions? options = null)
    {
        var o = options ?? new MapOptions();
        if (rows.Length == 0) throw new ArgumentException("Empty map.");
        var width = rows[0].Length;
        if (rows.Any(r => r.Length != width)) throw new ArgumentException("Map rows must have equal length.");

        var world = new World(width, rows.Length);
        var robotPlaced = false;

        for (var y = 0; y < rows.Length; y++)
            for (var x = 0; x < width; x++)
            {
                var c = rows[y][x];
                var cell = world.Cells[x, y];

                if (RipeCrops.TryGetValue(c, out var ripe)) { cell.Plant = Make(ripe, 2); continue; }
                if (RipeCrops.TryGetValue(char.ToUpperInvariant(c), out var sprout) && char.IsLower(c)) { cell.Plant = Make(sprout, 1); continue; }

                switch (c)
                {
                    case '.': break;
                    case 'f': cell.Terrain = Terrain.Fertile; break;
                    case 's': cell.Terrain = Terrain.Sand; break;
                    case '#': cell.Terrain = Terrain.Rock; break;
                    case 'T': cell.Terrain = Terrain.Tree; break;
                    case '~': cell.Terrain = Terrain.Water; break;
                    case 'M': cell.Structure = Structure.Mill; break;
                    case 'H': cell.Structure = Structure.Warehouse; break;
                    case 'E': cell.Structure = Structure.Charger; break;
                    case ';': cell.Plant = Make("Wheat", 0); break;
                    case '>': PlaceRobot(world, x, y, Facing.East, ref robotPlaced); break;
                    case '<': PlaceRobot(world, x, y, Facing.West, ref robotPlaced); break;
                    case '^': PlaceRobot(world, x, y, Facing.North, ref robotPlaced); break;
                    case 'v': PlaceRobot(world, x, y, Facing.South, ref robotPlaced); break;
                    case ']':
                        PlaceRobot(world, x, y, Facing.East, ref robotPlaced);
                        cell.Structure = Structure.Charger;
                        break;
                    default: throw new ArgumentException($"Unknown map symbol '{c}' at ({x},{y}).");
                }
            }

        if (!robotPlaced) throw new ArgumentException("Map has no robot.");

        var r = world.Robot;
        r.Energy = o.Energy;
        r.MaxEnergy = o.MaxEnergy > 0 ? o.MaxEnergy : Math.Max(50, o.Energy);
        if (o.Items is not null)
            foreach (var (item, qty) in o.Items) r.Inventory[item] = qty;
        if (o.Orders is not null) world.Orders.AddRange(o.Orders);
        return world;
    }

    private static Plant Make(string crop, int stage)
    {
        var needed = Crops.All[crop].GrowthNeeded;
        return new Plant
        {
            Crop = crop,
            GrowthNeeded = needed,
            Growth = stage switch { 2 => needed, 1 => needed / 2, _ => 0 }
        };
    }

    private static void PlaceRobot(World w, int x, int y, Facing facing, ref bool placed)
    {
        if (placed) throw new ArgumentException("Map has more than one robot.");
        placed = true;
        w.Robot.X = x;
        w.Robot.Y = y;
        w.Robot.Facing = facing;
    }
}
