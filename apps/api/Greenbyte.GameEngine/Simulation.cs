using Greenbyte.Domain;

namespace Greenbyte.GameEngine;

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
        foreach (var cell in world.Cells)
        {
            if (cell.Plant is null) continue;
            InitialPlants++;
            if (cell.Plant.Stage == 2) InitialRipe++;
        }
    }

    /// <summary>Сколько растений и созревших растений было на карте в начале (для целей миссий).</summary>
    public int InitialPlants { get; }
    public int InitialRipe { get; }

    public World World => _world;
    public IReadOnlyList<SimEvent> Events => _events;
    public int CommandCount { get; private set; }
    public int EnergySpent { get; private set; }

    // ---- чтение состояния (бесплатно, не команда) ----
    public int Energy => _world.Robot.Energy;
    public int MaxEnergy => _world.Robot.MaxEnergy;
    public int Credits => _world.Credits;
    public int Count(string item) => _world.Robot.Inventory.GetValueOrDefault(item);

    public int InventoryCount =>
        _world.Robot.Inventory.Where(kv => Items.IsGoods(kv.Key)).Sum(kv => kv.Value);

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

        if (!_world.InBounds(nx, ny) || !_world.Cells[nx, ny].IsPassable)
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
        if (cell.Plant is null)
            return Fail("Harvest", "nothing_to_harvest");
        if (cell.Plant.Stage < 2)
        {
            // Неспелое растение вырывается: поэтому перед сбором нужно проверять CanHarvest().
            var lost = cell.Plant;
            cell.Plant = null;
            _world.Uprooted++;
            Emit("uproot", r.X, r.Y, crop: lost.Crop, stage: lost.Stage);
            return Fail("Harvest", "not_ripe");
        }
        var plant = cell.Plant;
        if (!Spend(EnergyCosts.Harvest))
            return Fail("Harvest", "no_energy");

        var amount = Crops.All[plant.Crop].Yield + (cell.Terrain == Terrain.Fertile ? 1 : 0);
        cell.Plant = null;
        r.Inventory[plant.Crop] = Count(plant.Crop) + amount;
        _world.HarvestedTotal[plant.Crop] = _world.HarvestedTotal.GetValueOrDefault(plant.Crop) + amount;
        Emit("harvest", r.X, r.Y, crop: plant.Crop, amount: amount);
        EndCommand();
        return true;
    }

    public bool Plant(string crop)
    {
        BeginCommand();
        var r = _world.Robot;
        var cell = CurrentCell();
        if (crop is null || !Crops.All.TryGetValue(crop, out var def))
            return Fail("Plant", "unknown_crop");
        if (!cell.IsArable || cell.Structure != Structure.None || cell.Plant is not null)
            return Fail("Plant", "cell_occupied");
        if (Count(Items.SeedOf(crop)) <= 0)
            return Fail("Plant", "no_seeds");
        if (!Spend(EnergyCosts.Plant))
            return Fail("Plant", "no_energy");

        r.Inventory[Items.SeedOf(crop)]--;
        _world.PlantedTotal[crop] = _world.PlantedTotal.GetValueOrDefault(crop) + 1;
        cell.Plant = new Plant { Crop = crop, GrowthNeeded = def.GrowthNeeded };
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

        if (cell.Plant.Stage < 2) cell.Plant.WateredUnripe = true;
        cell.Plant.WaterLeft = cell.Terrain == Terrain.Sand ? Crops.WaterDuration / 2 : Crops.WaterDuration;
        Emit("water", r.X, r.Y, crop: cell.Plant.Crop, stage: cell.Plant.Stage);
        EndCommand();
        return true;
    }

    /// <summary>Удобрение: растение растёт вдвое быстрее (пока политое).</summary>
    public bool Fertilize()
    {
        BeginCommand();
        var r = _world.Robot;
        var cell = CurrentCell();
        if (cell.Plant is null)
            return Fail("Fertilize", "no_plant");
        if (cell.Plant.Fertilized)
            return Fail("Fertilize", "already_fertilized");
        if (Count(Items.Fertilizer) <= 0)
            return Fail("Fertilize", "no_fertilizer");
        if (!Spend(EnergyCosts.Fertilize))
            return Fail("Fertilize", "no_energy");

        r.Inventory[Items.Fertilizer]--;
        cell.Plant.Fertilized = true;
        Emit("fertilize", r.X, r.Y, crop: cell.Plant.Crop, stage: cell.Plant.Stage);
        EndCommand();
        return true;
    }

    /// <summary>Осмотр текущей клетки (⚡1). null — не хватило энергии.</summary>
    public CellInfo? Scan()
    {
        BeginCommand();
        var r = _world.Robot;
        var cell = CurrentCell();
        if (!Spend(EnergyCosts.Scan))
        {
            Fail("Scan", "no_energy");
            return null;
        }

        Emit("scan", r.X, r.Y, crop: cell.Plant?.Crop, stage: cell.Plant?.Stage);
        EndCommand();
        return new CellInfo(cell.Terrain.ToString(), cell.Structure.ToString(),
            cell.Plant?.Crop, cell.Plant?.Stage ?? 0, cell.Plant is { Stage: 2 });
    }

    // ---- производство ----
    /// <summary>Сдать весь урожай и продукты на склад (робот должен стоять на складе).</summary>
    public bool Deposit()
    {
        BeginCommand();
        var r = _world.Robot;
        if (CurrentCell().Structure != Structure.Warehouse)
            return Fail("Deposit", "not_at_warehouse");

        var items = r.Inventory
            .Where(kv => Items.IsGoods(kv.Key) && kv.Value > 0)
            .OrderBy(kv => kv.Key, StringComparer.Ordinal)
            .Select(kv => (kv.Key, kv.Value))
            .ToList();
        if (items.Count == 0)
            return Fail("Deposit", "nothing_to_deposit");
        if (!Spend(EnergyCosts.Deposit))
            return Fail("Deposit", "no_energy");

        foreach (var (item, qty) in items)
        {
            r.Inventory[item] = 0;
            _world.Warehouse[item] = _world.Warehouse.GetValueOrDefault(item) + qty;
            Emit("deposit", r.X, r.Y, crop: item, amount: qty);
        }
        EndCommand();
        return true;
    }

    /// <summary>Одна партия переработки на мельнице: 2 Wheat → 1 Flour, 2 Corn → 1 Cornmeal.</summary>
    public bool Process()
    {
        BeginCommand();
        var r = _world.Robot;
        if (CurrentCell().Structure != Structure.Mill)
            return Fail("Process", "not_at_mill");

        var recipe = Crops.Recipes.FirstOrDefault(x => Count(x.Input) >= x.InputQty);
        if (recipe is null)
            return Fail("Process", "nothing_to_process");
        if (!Spend(EnergyCosts.Process))
            return Fail("Process", "no_energy");

        r.Inventory[recipe.Input] = Count(recipe.Input) - recipe.InputQty;
        r.Inventory[recipe.Output] = Count(recipe.Output) + recipe.OutputQty;
        Emit("consume", r.X, r.Y, crop: recipe.Input, amount: recipe.InputQty);
        Emit("process", r.X, r.Y, crop: recipe.Output, amount: recipe.OutputQty);
        EndCommand();
        return true;
    }

    /// <summary>Выполнить все заказы, которые покрыты запасами склада (робот на складе).</summary>
    public bool Deliver()
    {
        BeginCommand();
        var r = _world.Robot;
        if (CurrentCell().Structure != Structure.Warehouse)
            return Fail("Deliver", "not_at_warehouse");
        if (!_world.Orders.Any(o => !o.Done && Stock(o.Item) >= o.Quantity))
            return Fail("Deliver", "no_order_ready");
        if (!Spend(EnergyCosts.Deliver))
            return Fail("Deliver", "no_energy");

        foreach (var order in _world.Orders)
        {
            if (order.Done || Stock(order.Item) < order.Quantity) continue;
            _world.Warehouse[order.Item] = Stock(order.Item) - order.Quantity;
            order.Done = true;
            _world.Credits += order.RewardCredits;
            _world.OrdersCompleted++;
            Emit("deliver", r.X, r.Y, crop: order.Item, amount: order.Quantity,
                reward: order.RewardCredits, orderId: order.Id);
        }
        EndCommand();
        return true;
    }

    /// <summary>Зарядить робота до максимума (на зарядной станции, бесплатно).</summary>
    public bool Recharge()
    {
        BeginCommand();
        var r = _world.Robot;
        if (CurrentCell().Structure != Structure.Charger)
            return Fail("Recharge", "not_at_charger");
        if (r.Energy >= r.MaxEnergy)
            return Fail("Recharge", "already_full");

        var restored = r.MaxEnergy - r.Energy;
        r.Energy = r.MaxEnergy;
        Emit("recharge", r.X, r.Y, amount: restored);
        EndCommand();
        return true;
    }

    // ---- внутренняя механика ----
    private int Stock(string item) => _world.Warehouse.GetValueOrDefault(item);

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
                plant.Growth += plant.Fertilized ? 2 : 1;
                if (plant.Stage != before)
                    Emit("grow", x, y, crop: plant.Crop, stage: plant.Stage);
            }
    }

    private void Emit(string type, int x, int y, string? crop = null, int? stage = null,
        int? amount = null, string? action = null, string? reason = null,
        int? reward = null, string? orderId = null)
    {
        var r = _world.Robot;
        _events.Add(new SimEvent(_world.Tick, type, x, y, r.Facing, r.Energy,
            crop, stage, amount, action, reason, reward, orderId));
    }
}
