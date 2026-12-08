using Greenbyte.Domain;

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
}

public static class Crops
{
    /// <summary>Культура → число тиков роста при поливе, нужных до созревания.</summary>
    public static readonly IReadOnlyDictionary<string, int> GrowthNeeded =
        new Dictionary<string, int> { ["Wheat"] = 4 };

    public const int WaterDuration = 4;
}

/// <summary>
/// Детерминированная симуляция. Каждая команда робота (успешная или нет) = один тик мира.
/// Никакого времени, случайности и внешнего ввода: одинаковые команды → одинаковый результат.
/// </summary>
public sealed class Simulation
{
    private static readonly (int dx, int dy)[] Deltas = { (0, -1), (1, 0), (0, 1), (-1, 0) };

    private readonly World _world;
    private readonly int _maxCommands;
    private readonly List<SimEvent> _events = new();

    public Simulation(World world, int maxCommands)
    {
        _world = world;
        _maxCommands = maxCommands;
    }

    public World World => _world;
    public IReadOnlyList<SimEvent> Events => _events;
    public int CommandCount { get; private set; }
    public int EnergySpent { get; private set; }

    public int Energy => _world.Robot.Energy;

    public int InventoryCount =>
        _world.Robot.Inventory.Where(kv => kv.Key != Items.Seeds).Sum(kv => kv.Value);

    public bool CanHarvest() => CurrentCell().Plant is { Stage: 2 };

    // ---- движение ----
    public bool MoveForward() => Move(forward: true);
    public bool MoveBackward() => Move(forward: false);

    public bool TurnLeft() => Turn(3);
    public bool TurnRight() => Turn(1);

    private bool Move(bool forward)
    {
        BeginCommand();
        var r = _world.Robot;
        var dir = (Facing)(((int)r.Facing + (forward ? 0 : 2)) % 4);
        var (dx, dy) = Deltas[(int)dir];
        int nx = r.X + dx, ny = r.Y + dy;
        var action = forward ? "MoveForward" : "MoveBackward";

        if (!_world.InBounds(nx, ny) || _world.Cells[nx, ny].Terrain == Terrain.Rock)
            return Fail(action, "blocked");
        if (!Spend(EnergyCosts.Move))
            return Fail(action, "no_energy");

        r.X = nx;
        r.Y = ny;
        Emit("move", r.X, r.Y);
        EndCommand();
        return true;
    }

    private bool Turn(int quarterTurnsClockwise)
    {
        BeginCommand();
        var r = _world.Robot;
        r.Facing = (Facing)(((int)r.Facing + quarterTurnsClockwise) % 4);
        Emit("turn", r.X, r.Y);
        EndCommand();
        return true;
    }

    // ---- работа с растениями ----
    public bool Harvest()
    {
        BeginCommand();
        var r = _world.Robot;
        var cell = CurrentCell();
        if (cell.Plant is not { Stage: 2 } plant)
            return Fail("Harvest", "nothing_to_harvest");
        if (!Spend(EnergyCosts.Harvest))
            return Fail("Harvest", "no_energy");

        cell.Plant = null;
        r.Inventory[plant.Crop] = r.Inventory.GetValueOrDefault(plant.Crop) + 1;
        Emit("harvest", r.X, r.Y, crop: plant.Crop, amount: 1);
        EndCommand();
        return true;
    }

    public bool Plant(string crop)
    {
        BeginCommand();
        var r = _world.Robot;
        var cell = CurrentCell();
        if (crop is null || !Crops.GrowthNeeded.TryGetValue(crop, out var needed))
            return Fail("Plant", "unknown_crop");
        if (cell.Terrain != Terrain.Soil || cell.Plant is not null)
            return Fail("Plant", "cell_occupied");
        if (r.Inventory.GetValueOrDefault(Items.Seeds) <= 0)
            return Fail("Plant", "no_seeds");
        if (!Spend(EnergyCosts.Plant))
            return Fail("Plant", "no_energy");

        r.Inventory[Items.Seeds]--;
        cell.Plant = new Plant { Crop = crop, GrowthNeeded = needed };
        Emit("plant", r.X, r.Y, crop: crop, stage: 0);
        EndCommand();
        return true;
    }

    public bool Water()
    {
        BeginCommand();
        var r = _world.Robot;
        var cell = CurrentCell();
        if (cell.Plant is null)
            return Fail("Water", "no_plant");
        if (!Spend(EnergyCosts.Water))
            return Fail("Water", "no_energy");

        cell.Plant.WaterLeft = Crops.WaterDuration;
        Emit("water", r.X, r.Y, crop: cell.Plant.Crop, stage: cell.Plant.Stage);
        EndCommand();
        return true;
    }

    // ---- внутренняя механика ----
    private Cell CurrentCell() => _world.Cells[_world.Robot.X, _world.Robot.Y];

    private void BeginCommand()
    {
        if (++CommandCount > _maxCommands)
            throw new CommandLimitExceededException(_maxCommands);
    }

    private bool Spend(int cost)
    {
        if (_world.Robot.Energy < cost) return false;
        _world.Robot.Energy -= cost;
        EnergySpent += cost;
        return true;
    }

    private bool Fail(string action, string reason)
    {
        var r = _world.Robot;
        Emit("fail", r.X, r.Y, action: action, reason: reason);
        EndCommand();
        return false;
    }

    private void EndCommand() => Advance();

    /// <summary>Один тик мира: политые растения растут. Порядок обхода фиксирован (y, затем x).</summary>
    private void Advance()
    {
        _world.Tick++;
        for (var y = 0; y < _world.Height; y++)
            for (var x = 0; x < _world.Width; x++)
            {
                var plant = _world.Cells[x, y].Plant;
                if (plant is null || plant.WaterLeft <= 0) continue;

                var before = plant.Stage;
                plant.WaterLeft--;
                plant.Growth++;
                if (plant.Stage != before)
                    Emit("grow", x, y, crop: plant.Crop, stage: plant.Stage);
            }
    }

    private void Emit(string type, int x, int y, string? crop = null, int? stage = null,
        int? amount = null, string? action = null, string? reason = null)
    {
        var r = _world.Robot;
        _events.Add(new SimEvent(_world.Tick, type, x, y, r.Facing, r.Energy,
            crop, stage, amount, action, reason));
    }
}
