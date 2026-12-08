namespace Greenbyte.Sdk;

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
    bool CanHarvest();
    int Energy { get; }
    int InventoryCount { get; }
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
    public static bool Plant(string crop) => H.Plant(crop);
    public static bool Water() => H.Water();

    /// <summary>Есть ли на текущей клетке созревшее растение.</summary>
    public static bool CanHarvest() => H.CanHarvest();
    /// <summary>Синоним CanHarvest() — имя из ТЗ.</summary>
    public static bool IsCropReady() => H.CanHarvest();

    public static int Energy => H.Energy;
    /// <summary>Количество собранного урожая в инвентаре (семена не считаются).</summary>
    public static int InventoryCount => H.InventoryCount;
}
