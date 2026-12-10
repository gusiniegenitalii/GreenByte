using Greenbyte.Application;
using Greenbyte.Application.Players;
using Greenbyte.Compiler;
using Greenbyte.Execution;
using Greenbyte.GameEngine;
using Greenbyte.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Greenbyte.IntegrationTests;

/// <summary>Каждая миссия проверяется настоящим пайплайном: компилятор → Worker-процесс → симуляция → оценка.</summary>
public class MissionTests
{
    private static readonly RunProgramService Service = new(
        new CompilerService(),
        new ProcessCodeExecutor(Options.Create(new ExecutionOptions()), NullLogger<ProcessCodeExecutor>.Instance),
        NullLogger<RunProgramService>.Instance);

    private static async Task<RunResponse> Run(string levelId, string code) =>
        (await Service.RunAsync(new RunRequest(levelId, code), CancellationToken.None))!;

    [Fact]
    public async Task EveryMission_HasAReferenceSolution_ThatScoresFull_OnAllHiddenVariants()
    {
        foreach (var level in Levels.List)
        {
            Assert.True(MissionSolutions.All.ContainsKey(level.Id), $"{level.Id}: no reference solution");
            var r = await Run(level.Id, MissionSolutions.All[level.Id]);

            Assert.True(r.Status == "completed", $"{level.Id}: {r.Status} {r.Error} " +
                string.Join(";", r.Diagnostics.Select(d => $"{d.Line}:{d.Message}")));
            Assert.True(r.Evaluation!.GoalMet, $"{level.Id}: goal not met ({r.Evaluation.Progress}/{r.Evaluation.Goal})");
            Assert.Equal(level.Variants.Count, r.Evaluation.Variants.Count);
            Assert.True(r.Evaluation.Variants.All(v => v.Passed),
                $"{level.Id}: failed variants " + string.Join(",", r.Evaluation.Variants.Where(v => !v.Passed).Select(v => v.Name)));
            Assert.True(r.Evaluation.Score == 100, $"{level.Id}: score {r.Evaluation.Score}");
        }
    }

    [Fact]
    public async Task StarterCode_NeverSolvesTheMission_ExceptTheFirstOne()
    {
        foreach (var level in Levels.List.Where(l => l.Id != "level-01"))
        {
            var r = await Run(level.Id, level.StarterCode);
            var solved = r.Status == "completed" && r.Evaluation!.GoalMet;
            Assert.False(solved, $"{level.Id}: the starter code already solves the mission");
        }
    }

    [Fact]
    public async Task BrokenStarterOfLevel6_IsACompileError_WithLineNumbers()
    {
        var r = await Run("level-06", Levels.Find("level-06")!.StarterCode);
        Assert.Equal("compile_error", r.Status);
        Assert.Contains(r.Diagnostics, d => d.Line == 1);
        Assert.Contains(r.Diagnostics, d => d.Line == 5);   // Harvset
    }

    // ---- универсальность: решение «под одну карту» не получает полный балл ----
    [Fact]
    public async Task Level7_HardcodedForTheVisibleMap_FailsHiddenVariants()
    {
        const string hardcoded =
            "Drone.MoveForward(); Drone.Harvest();\nDrone.MoveForward(); Drone.MoveForward(); Drone.Harvest();\n" +
            "Drone.MoveForward(); Drone.MoveForward(); Drone.Harvest();\n";
        var r = await Run("level-07", hardcoded);

        Assert.True(r.Evaluation!.GoalMet);                          // на видимой карте работает
        Assert.True(r.Evaluation.Variants.All(v => !v.Passed));      // на других — нет
        Assert.True(r.Evaluation.Score < 100);
        Assert.Equal(5, r.Evaluation.Breakdown.Universality);
    }

    [Fact]
    public async Task Level7_BlindHarvest_UprootsSprouts_AndFailsTheGoal()
    {
        var r = await Run("level-07", string.Concat(Enumerable.Repeat("Drone.MoveForward();\nDrone.Harvest();\n", 5)));
        Assert.False(r.Evaluation!.GoalMet);
        Assert.Equal(0, r.Evaluation.Score);
    }

    [Fact]
    public async Task Level10_IgnoringLowEnergy_FailsOnTheVisibleMap()
    {
        var r = await Run("level-10", string.Concat(Enumerable.Repeat("Drone.MoveForward();\nDrone.Harvest();\n", 4)));
        Assert.False(r.Evaluation!.GoalMet);
    }

    [Fact]
    public async Task Level11_LoopTooShort_FailsTheLongRow()
    {
        var r = await Run("level-11", "for (int i = 0; i < 5; i++) { Drone.MoveForward(); Drone.Harvest(); }");
        Assert.True(r.Evaluation!.GoalMet);
        Assert.Contains(r.Evaluation.Variants, v => !v.Passed);
        Assert.True(r.Evaluation.Score < 100);
    }

    [Fact]
    public async Task Level12_BlindLoop_UprootsTheSeedlingAfterTheRow()
    {
        const string blind = "for (int i = 0; i < 8; i++) { Drone.MoveForward(); Drone.Harvest(); }";
        var r = await Run("level-12", blind);
        Assert.False(r.Evaluation!.GoalMet);
    }

    // ---- советы привязаны к этапу ----
    [Fact]
    public async Task RepeatedCode_GetsALoopAdvice_OnlyFromTheLoopStage()
    {
        var repeated = string.Concat(Enumerable.Repeat("Drone.MoveForward();\nDrone.Harvest();\n", 4));

        var early = await Run("level-03", repeated);          // этап 1
        Assert.Equal(0, early.Advice.Count);

        var late = await Run("level-11", repeated);           // этап 3
        Assert.Contains(late.Advice, a => a.Code == "GBA002");
    }

    // ---- каталог в БД совпадает с кодом ----
    [Fact]
    public void MigrationsContain_EveryMission_WithMatchingOrderTitleAndStage()
    {
        var sql = string.Join("\n", MigrationRunner.LoadMigrations().Select(m => m.Sql));
        for (var i = 0; i < Levels.List.Count; i++)
        {
            var l = Levels.List[i];
            Assert.Contains($"('{l.Id}', {i + 1}, '{l.Title}', {l.Stage})", sql);
        }
    }

    [Fact]
    public void LevelInfo_ExposesLearningContent()
    {
        var info = Service.GetLevel("level-11")!;
        Assert.Equal(3, info.Stage);
        Assert.Equal("Циклы", info.StageTitle);
        Assert.Equal(2, info.HiddenTests);
        Assert.NotNull(info.Concept);
        Assert.True(info.Hints.Count >= 3);
        Assert.Equal(5, info.GoalTarget);
    }
}

public class CatalogMigrationTests
{
    [Fact]
    public void MigrationsContain_EveryAchievementAndTechnology()
    {
        var sql = string.Join("\n", MigrationRunner.LoadMigrations().Select(m => m.Sql));
        foreach (var a in Achievements.All)
            Assert.Contains($"('{a.Id}', '{a.Title.Replace("'", "''")}', '{a.Description.Replace("'", "''")}')", sql);
        foreach (var t in TechTree.All)
            Assert.Contains($"('{t.Id}', '{t.Branch}', '{t.Title.Replace("'", "''")}', {t.Cost})", sql);
        Assert.Contains("token_hash", sql);
    }
}
