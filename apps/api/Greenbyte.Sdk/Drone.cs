namespace Greenbyte.Sdk;

/// <summary>Результат Drone.Scan(): что находится на текущей клетке.</summary>
public sealed class ScanInfo
{
    public string Terrain { get; init; } = "";
    public string Structure { get; init; } = "";
    public string? Crop { get; init; }
    public int Stage { get; init; }
    public bool IsRipe { get; init; }
}

/// <summary>Мост между пользовательским кодом и симуляцией. Реализуется только внутри Worker.</summary>
public interface IDroneHost
{
    bool MoveForward();
    bool MoveBackward();
    bool TurnLeft();
    bool TurnRight();
    bool Harvest();
    bool Plant(string crop);
    bool Water();
    bool Fertilize();
    ScanInfo? Scan();
    bool Deposit();
    bool Process();
    bool Deliver();
    bool Recharge();
    bool CanHarvest();
    int Energy { get; }
    int MaxEnergy { get; }
    int Credits { get; }
    int InventoryCount { get; }
    int Count(string item);
}

/// <summary>
/// Единственная точка доступа пользовательской программы к миру.
/// Программа не получает ссылок на симуляцию — только эти методы.
/// </summary>
public static class Drone
{
    // internal: пользовательский код не может подменить хост (доступно только Greenbyte.Worker).
    internal static IDroneHost? Host { get; set; }

    private static IDroneHost H =>
        Host ?? throw new InvalidOperationException("Drone is not connected to a simulation.");

    public static bool MoveForward() => H.MoveForward();
    public static bool MoveBackward() => H.MoveBackward();
    public static bool TurnLeft() => H.TurnLeft();
    public static bool TurnRight() => H.TurnRight();

    public static bool Harvest() => H.Harvest();
    /// <summary>Посадить культуру: "Wheat", "Carrot", "Potato", "Corn", "Pumpkin". Нужны семена.</summary>
    public static bool Plant(string crop) => H.Plant(crop);
    public static bool Water() => H.Water();
    /// <summary>Удобрить растение на текущей клетке (⚡3, нужен Fertilizer).</summary>
    public static bool Fertilize() => H.Fertilize();
    /// <summary>Осмотреть текущую клетку (⚡1). null, если не хватило энергии.</summary>
    public static ScanInfo? Scan() => H.Scan();

    /// <summary>Сдать весь урожай и продукты на склад (стоя на складе).</summary>
    public static bool Deposit() => H.Deposit();
    /// <summary>Переработать одну партию на мельнице (стоя на мельнице).</summary>
    public static bool Process() => H.Process();
    /// <summary>Выполнить готовые заказы из запасов склада (стоя на складе).</summary>
    public static bool Deliver() => H.Deliver();
    /// <summary>Зарядиться до максимума (стоя на зарядной станции).</summary>
    public static bool Recharge() => H.Recharge();

    /// <summary>Есть ли на текущей клетке созревшее растение.</summary>
    public static bool CanHarvest() => H.CanHarvest();
    /// <summary>Синоним CanHarvest() — имя из ТЗ.</summary>
    public static bool IsCropReady() => H.CanHarvest();

    public static int Energy => H.Energy;
    public static int MaxEnergy => H.MaxEnergy;
    public static int Credits => H.Credits;
    /// <summary>Количество собранного урожая и продуктов в инвентаре (семена и удобрения не считаются).</summary>
    public static int InventoryCount => H.InventoryCount;
    /// <summary>Количество конкретного предмета в инвентаре: Drone.Count("Wheat"), Drone.Count("WheatSeed").</summary>
    public static int Count(string item) => H.Count(item);
}
