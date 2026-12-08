using System.Text.Json;
using System.Text.Json.Serialization;

namespace Greenbyte.Domain;

public sealed record PlantSnapshot(string Crop, int Stage);
public sealed record CellSnapshot(int X, int Y, Terrain Terrain, PlantSnapshot? Plant);
public sealed record RobotSnapshot(int X, int Y, Facing Facing, int Energy, int MaxEnergy,
    Dictionary<string, int> Inventory);
public sealed record WorldSnapshot(int Width, int Height, int Tick,
    IReadOnlyList<CellSnapshot> Cells, RobotSnapshot Robot);

/// <summary>
/// Событие симуляции. Для типа "grow" X/Y — координаты растения, для остальных — позиция робота
/// после события. Facing/Energy — состояние робота после события.
/// Типы: move, turn, harvest, plant, water, grow, fail.
/// </summary>
public sealed record SimEvent(
    int Tick, string Type, int X, int Y, Facing Facing, int Energy,
    string? Crop = null, int? Stage = null, int? Amount = null,
    string? Action = null, string? Reason = null);

public sealed record Evaluation(
    bool GoalMet, int Harvested, int Goal, int Commands, int EnergySpent,
    int Score, int MaxScore, string Note);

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
