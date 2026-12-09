using System.Text.Json;
using System.Text.Json.Serialization;

namespace Greenbyte.Domain;

public sealed record PlantSnapshot(string Crop, int Stage);
public sealed record CellSnapshot(int X, int Y, Terrain Terrain, Structure Structure, PlantSnapshot? Plant);
public sealed record RobotSnapshot(int X, int Y, Facing Facing, int Energy, int MaxEnergy,
    Dictionary<string, int> Inventory);
public sealed record OrderSnapshot(string Id, string Item, int Quantity, int RewardCredits, bool Done);
public sealed record WorldSnapshot(int Width, int Height, int Tick,
    IReadOnlyList<CellSnapshot> Cells, RobotSnapshot Robot,
    Dictionary<string, int> Warehouse, int Credits, IReadOnlyList<OrderSnapshot> Orders);

/// <summary>Результат Drone.Scan().</summary>
public sealed record CellInfo(string Terrain, string Structure, string? Crop, int Stage, bool IsRipe);

/// <summary>
/// Событие симуляции. Для типа "grow" X/Y — координаты растения, для остальных — позиция робота
/// после события. Facing/Energy — состояние робота после события.
/// Типы: move, turn, harvest, uproot, plant, water, fertilize, scan, grow, deposit, consume,
/// process, deliver, recharge, fail. Crop — название культуры или предмета; Amount — количество.
/// </summary>
public sealed record SimEvent(
    int Tick, string Type, int X, int Y, Facing Facing, int Energy,
    string? Crop = null, int? Stage = null, int? Amount = null,
    string? Action = null, string? Reason = null, int? Reward = null, string? OrderId = null);

/// <summary>Вклад каждого критерия в итоговую оценку (ТЗ, раздел 12): 50 / 20 / 15 / 15.</summary>
public sealed record ScoreBreakdown(int Completion, int Efficiency, int Energy, int Universality);

/// <summary>Результат прогона на одном из скрытых тестовых вариантов поля.</summary>
public sealed record VariantResult(string Name, bool Passed);

public sealed record Evaluation(
    bool GoalMet, int Progress, int Goal, int Commands, int EnergySpent,
    int Score, int MaxScore, ScoreBreakdown Breakdown, IReadOnlyList<VariantResult> Variants);

public sealed record ExecutionStats(int Commands, int EnergySpent);

public sealed record ExecutionRequest(string AssemblyBase64, string LevelId, int MaxCommands);

/// <summary>Status: completed | runtime_error | command_limit | timeout | worker_error.</summary>
public sealed record ExecutionResult(
    string Status,
    IReadOnlyList<SimEvent> Events,
    WorldSnapshot? Final,
    Evaluation? Evaluation,
    string? Error,
    ExecutionStats? Stats);

public static class GreenbyteJson
{
    public static readonly JsonSerializerOptions Options = Create();

    private static JsonSerializerOptions Create()
    {
        var o = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };
        o.Converters.Add(new JsonStringEnumConverter());
        return o;
    }
}
