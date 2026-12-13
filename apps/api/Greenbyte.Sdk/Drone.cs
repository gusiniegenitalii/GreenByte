namespace Greenbyte.Sdk;

/// <summary>Результат <c>Drone.Scan()</c>: что находится на текущей клетке.</summary>
public sealed class ScanInfo
{
    /// <summary>Тип местности: Soil, Fertile, Sand, Rock, Tree или Water.</summary>
    public string Terrain { get; init; } = "";
    /// <summary>Объект на клетке: None, Mill, Warehouse или Charger.</summary>
    public string Structure { get; init; } = "";
    /// <summary>Название культуры или null, если растения нет.</summary>
    public string? Crop { get; init; }
    /// <summary>Стадия роста: 0 — семя, 1 — росток, 2 — созрело.</summary>
    public int Stage { get; init; }
    /// <summary>true, если растение созрело и его можно собрать.</summary>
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
/// Робот BYTE: единственная точка доступа программы к миру.
/// Программа не получает ссылок на симуляцию — только эти команды.
/// </summary>
public static class Drone
{
    // internal: пользовательский код не может подменить хост (доступно только Greenbyte.Worker).
    internal static IDroneHost? Host { get; set; }

    private static IDroneHost H =>
        Host ?? throw new InvalidOperationException("Drone is not connected to a simulation.");

    /// <summary>Шаг вперёд (⚡1). Вернёт false, если путь закрыт (стена, камень, дерево, вода) или не хватает энергии.</summary>
    public static bool MoveForward() => H.MoveForward();
    /// <summary>Шаг назад (⚡1). Вернёт false, если путь закрыт.</summary>
    public static bool MoveBackward() => H.MoveBackward();
    /// <summary>Повернуть налево на месте (бесплатно, но занимает один такт).</summary>
    public static bool TurnLeft() => H.TurnLeft();
    /// <summary>Повернуть направо на месте (бесплатно, но занимает один такт).</summary>
    public static bool TurnRight() => H.TurnRight();

    /// <summary>Собрать спелое растение на текущей клетке (⚡2). Внимание: неспелое растение будет вырвано!</summary>
    public static bool Harvest() => H.Harvest();
    /// <summary>Посадить культуру на текущей клетке (⚡2). Нужны семена этой культуры.</summary>
    /// <param name="crop">Название культуры: "Wheat", "Carrot", "Potato", "Corn" или "Pumpkin".</param>
    public static bool Plant(string crop) => H.Plant(crop);
    /// <summary>Полить растение на текущей клетке (⚡1). Растёт только политое растение.</summary>
    public static bool Water() => H.Water();
    /// <summary>Удобрить растение на текущей клетке (⚡3): рост вдвое быстрее. Нужен Fertilizer.</summary>
    public static bool Fertilize() => H.Fertilize();
    /// <summary>Осмотреть текущую клетку (⚡1). Вернёт null, если не хватило энергии.</summary>
    public static ScanInfo? Scan() => H.Scan();

    /// <summary>Сдать весь урожай и продукты на склад (⚡1). Робот должен стоять на складе.</summary>
    public static bool Deposit() => H.Deposit();
    /// <summary>Переработать одну партию на мельнице (⚡2): 2 Wheat → 1 Flour, 2 Corn → 1 Cornmeal.</summary>
    public static bool Process() => H.Process();
    /// <summary>Выполнить заказы, покрытые запасами склада (⚡1). Робот должен стоять на складе.</summary>
    public static bool Deliver() => H.Deliver();
    /// <summary>Зарядиться до максимума (бесплатно). Робот должен стоять на зарядной станции.</summary>
    public static bool Recharge() => H.Recharge();

    /// <summary>Есть ли на текущей клетке созревшее растение. Бесплатно и не занимает такт.</summary>
    public static bool CanHarvest() => H.CanHarvest();
    /// <summary>Синоним <c>CanHarvest()</c>.</summary>
    public static bool IsCropReady() => H.CanHarvest();

    /// <summary>Текущий заряд робота.</summary>
    public static int Energy => H.Energy;
    /// <summary>Максимальный заряд робота.</summary>
    public static int MaxEnergy => H.MaxEnergy;
    /// <summary>Накопленные кредиты.</summary>
    public static int Credits => H.Credits;
    /// <summary>Количество собранного урожая и продуктов в инвентаре (семена и удобрения не считаются).</summary>
    public static int InventoryCount => H.InventoryCount;
    /// <summary>Количество конкретного предмета в инвентаре.</summary>
    /// <param name="item">Название предмета, например "Wheat" или "WheatSeed".</param>
    public static int Count(string item) => H.Count(item);
}
