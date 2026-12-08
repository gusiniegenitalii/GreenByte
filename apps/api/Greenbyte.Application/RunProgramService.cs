using Greenbyte.Compiler;
using Greenbyte.Domain;
using Greenbyte.Execution;
using Greenbyte.GameEngine;
using Microsoft.Extensions.Logging;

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

public sealed record LevelSummary(string Id, string Title);

public sealed record LevelInfo(
    string Id, string Title, string Description, string StarterCode,
    string GoalText, int GoalTarget, int MaxCommands, WorldSnapshot World);

public sealed class RunProgramService(
    CompilerService compiler, ICodeExecutor executor, ILogger<RunProgramService> logger)
{
    public IReadOnlyList<LevelSummary> GetLevels() =>
        Levels.List.Select(l => new LevelSummary(l.Id, l.Title)).ToList();

    public LevelInfo? GetLevel(string id)
    {
        var level = Levels.Find(id);
        return level is null
            ? null
            : new LevelInfo(level.Id, level.Title, level.Description, level.StarterCode,
                level.GoalText, level.GoalTarget, level.MaxCommands, level.CreateWorld().ToSnapshot());
    }

    /// <summary>null — уровень не найден.</summary>
    public async Task<RunResponse?> RunAsync(RunRequest request, CancellationToken ct)
    {
        var level = Levels.Find(request.LevelId);
        if (level is null) return null;

        var clock = System.Diagnostics.Stopwatch.StartNew();
        var compiled = compiler.Compile(request.Code ?? "");
        if (!compiled.Success || compiled.Assembly is null)
        {
            // Исходный код игрока в логи не пишем — только метаданные.
            logger.LogInformation("Run {Level}: compile_error ({Errors} errors, {Length} chars, {Ms} ms)",
                level.Id, compiled.Diagnostics.Count(d => d.Severity == "Error"),
                request.Code?.Length ?? 0, clock.ElapsedMilliseconds);
            return new RunResponse("compile_error", compiled.Diagnostics, Array.Empty<SimEvent>(),
                null, null, null, null);
        }

        var result = await executor.ExecuteAsync(
            new ExecutionRequest(Convert.ToBase64String(compiled.Assembly), level.Id, level.MaxCommands), ct);

        var level2 = result.Status == "completed" ? LogLevel.Information : LogLevel.Warning;
        logger.Log(level2, "Run {Level}: {Status} (commands={Commands}, energy={Energy}, score={Score}, {Ms} ms)",
            level.Id, result.Status, result.Stats?.Commands, result.Stats?.EnergySpent,
            result.Evaluation?.Score, clock.ElapsedMilliseconds);

        return new RunResponse(result.Status, compiled.Diagnostics, result.Events, result.Final,
            result.Evaluation, result.Error, result.Stats);
    }
}
