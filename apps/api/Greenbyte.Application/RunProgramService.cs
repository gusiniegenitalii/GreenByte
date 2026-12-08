using Greenbyte.Compiler;
using Greenbyte.Domain;
using Greenbyte.Execution;
using Greenbyte.GameEngine;

namespace Greenbyte.Application;

public sealed record RunRequest(string LevelId, string Code);

/// <summary>Status: compile_error | completed | runtime_error | command_limit | timeout | worker_error.</summary>
public sealed record RunResponse(
    string Status,
    IReadOnlyList<CompilerDiagnostic> Diagnostics,
    IReadOnlyList<SimEvent> Events,
    WorldSnapshot? Final,
    Evaluation? Evaluation,
    string? Error,
    ExecutionStats? Stats);

public sealed record LevelInfo(
    string Id, string Title, string Description, string StarterCode,
    string GoalCrop, int GoalHarvest, int MaxCommands, WorldSnapshot World);

public sealed class RunProgramService(CompilerService compiler, ICodeExecutor executor)
{
    public LevelInfo? GetLevel(string id)
    {
        var level = Levels.Find(id);
        return level is null
            ? null
            : new LevelInfo(level.Id, level.Title, level.Description, level.StarterCode,
                level.GoalCrop, level.GoalHarvest, level.MaxCommands, level.CreateWorld().ToSnapshot());
    }

    /// <summary>null — уровень не найден.</summary>
    public async Task<RunResponse?> RunAsync(RunRequest request, CancellationToken ct)
    {
        var level = Levels.Find(request.LevelId);
        if (level is null) return null;

        var compiled = compiler.Compile(request.Code ?? "");
        if (!compiled.Success || compiled.Assembly is null)
            return new RunResponse("compile_error", compiled.Diagnostics, Array.Empty<SimEvent>(),
                null, null, null, null);

        var result = await executor.ExecuteAsync(
            new ExecutionRequest(Convert.ToBase64String(compiled.Assembly), level.Id, level.MaxCommands), ct);

        return new RunResponse(result.Status, compiled.Diagnostics, result.Events, result.Final,
            result.Evaluation, result.Error, result.Stats);
    }
}
