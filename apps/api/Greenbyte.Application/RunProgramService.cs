using Greenbyte.Application.Players;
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
    ExecutionStats? Stats,
    IReadOnlyList<Advice> Advice,
    ProgressUpdate? Progress = null);

public sealed record LevelSummary(
    string Id, string Title, int Stage, string StageTitle, int Difficulty, int Xp);

public sealed record LevelInfo(
    string Id, string Title, string Description, string StarterCode,
    string GoalText, int GoalTarget, int MaxCommands,
    int Stage, string StageTitle, int Difficulty, int Xp, int HiddenTests,
    IReadOnlyList<DialogLine> Dialog, Concept? Concept, IReadOnlyList<string> Hints,
    WorldSnapshot World);

public sealed class RunProgramService(
    CompilerService compiler, ICodeExecutor executor, ILogger<RunProgramService> logger)
{
    public IReadOnlyList<LevelSummary> GetLevels() =>
        Levels.List.Select(l => new LevelSummary(l.Id, l.Title, l.Stage, StageTitle(l), l.Difficulty, l.Xp)).ToList();

    public LevelInfo? GetLevel(string id)
    {
        var level = Levels.Find(id);
        if (level is null) return null;

        var world = level.CreateWorld();
        var target = level.Goal.Measure(new Simulation(level.CreateWorld(), 1)).Target;
        return new LevelInfo(level.Id, level.Title, level.Description, level.StarterCode,
            level.Goal.Text, target, level.MaxCommands,
            level.Stage, StageTitle(level), level.Difficulty, level.Xp, level.Variants.Count,
            level.Dialog, level.Concept, level.Hints, world.ToSnapshot());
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
                null, null, null, null, Array.Empty<Advice>());
        }

        var result = await executor.ExecuteAsync(
            new ExecutionRequest(Convert.ToBase64String(compiled.Assembly), level.Id, level.MaxCommands), ct);

        var logLevel = result.Status == "completed" ? LogLevel.Information : LogLevel.Warning;
        logger.Log(logLevel, "Run {Level}: {Status} (commands={Commands}, energy={Energy}, score={Score}, {Ms} ms)",
            level.Id, result.Status, result.Stats?.Commands, result.Stats?.EnergySpent,
            result.Evaluation?.Score, clock.ElapsedMilliseconds);

        return new RunResponse(result.Status, compiled.Diagnostics, result.Events, result.Final,
            result.Evaluation, result.Error, result.Stats,
            CodeAdvisor.Analyze(request.Code ?? "", level.Stage));
    }

    private static string StageTitle(Level level) =>
        Stages.Titles.GetValueOrDefault(level.Stage, $"Этап {level.Stage}");
}
