using System.Diagnostics;
using Greenbyte.Application;
using Greenbyte.Compiler;
using Greenbyte.Execution;
using Greenbyte.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Greenbyte.IntegrationTests;

/// <summary>Сквозные тесты: компиляция → реальный Worker-процесс → симуляция.</summary>
public class IsolationTests
{
    private static readonly RunProgramService Service = new(
        new CompilerService(),
        new ProcessCodeExecutor(
            Options.Create(new ExecutionOptions { TimeoutMs = 4000, MaxMemoryBytes = 128L * 1024 * 1024 }),
            NullLogger<ProcessCodeExecutor>.Instance),
        NullLogger<RunProgramService>.Instance);

    private static Task<RunResponse?> Run(string code) =>
        Service.RunAsync(new RunRequest("level-01", code), CancellationToken.None);

    [Fact]
    public async Task SampleProgram_CompletesLevel()
    {
        var r = (await Run("Drone.MoveForward();\nDrone.Harvest();\nDrone.MoveForward();\nDrone.Harvest();"))!;
        Assert.Equal("completed", r.Status);
        Assert.True(r.Evaluation!.GoalMet);
        Assert.Equal(85, r.Evaluation.Score);
    }

    [Fact]
    public async Task ForLoop_HarvestsFourWheat()
    {
        var r = (await Run("for (int i = 0; i < 4; i++) { Drone.MoveForward(); Drone.Harvest(); }"))!;
        Assert.Equal(2, r.Evaluation!.Progress);   // прогресс ограничен целью миссии (2)
        Assert.Equal(4, r.Final!.Robot.Inventory["Wheat"]);
    }

    private const string Level2Solution = """
        for (int i = 0; i < 4; i++) { Drone.MoveForward(); Drone.Harvest(); }
        Drone.MoveForward();
        Drone.Process(); Drone.Process();
        Drone.MoveForward(); Drone.MoveForward();
        Drone.Deposit(); Drone.Deliver();
        """;

    [Fact]
    public async Task Level2_OrderChain_CompletesWithFullScore()
    {
        var r = (await Service.RunAsync(new RunRequest("level-02", Level2Solution), CancellationToken.None))!;
        Assert.Equal("completed", r.Status);
        Assert.True(r.Evaluation!.GoalMet);
        Assert.Equal(85, r.Evaluation.Score);
        Assert.Equal(40, r.Final!.Credits);
        Assert.True(r.Final.Orders[0].Done);
    }

    [Fact]
    public async Task Level2_StarterCode_IsValidButIncomplete()
    {
        var starter = Service.GetLevel("level-02")!.StarterCode;
        var r = (await Service.RunAsync(new RunRequest("level-02", starter), CancellationToken.None))!;
        Assert.Equal("completed", r.Status);
        Assert.False(r.Evaluation!.GoalMet);
    }

    [Fact]
    public void LevelList_HasBothLevels() =>
        Assert.Equal(new[] { "level-01", "level-02" }, Service.GetLevels().Select(l => l.Id).ToArray());

    [Fact]
    public async Task InfiniteLoop_IsKilledByTimeout()
    {
        var sw = Stopwatch.StartNew();
        var r = (await Run("while (true) { }"))!;
        Assert.Equal("timeout", r.Status);
        Assert.True(sw.ElapsedMilliseconds < 8000);
    }

    [Fact]
    public async Task InfiniteLoopWithCommands_HitsCommandLimit()
    {
        var r = (await Run("while (true) { Drone.TurnLeft(); }"))!;
        Assert.Equal("command_limit", r.Status);
    }

    [Fact]
    public async Task RuntimeException_IsReported()
    {
        var r = (await Run("int[] a = new int[1]; a[5] = 1;"))!;
        Assert.Equal("runtime_error", r.Status);
        Assert.Contains("IndexOutOfRange", r.Error);
    }

    [Fact]
    public async Task MemoryBomb_IsContained()
    {
        var r = (await Run("var l = new List<byte[]>(); while (true) l.Add(new byte[50_000_000]);"))!;
        Assert.Contains(r.Status, new[] { "runtime_error", "worker_error", "timeout" });
    }

    [Fact]
    public async Task StackOverflow_IsContained()
    {
        var r = (await Run("void F(int n) { F(n + 1); } F(0);"))!;
        Assert.Contains(r.Status, new[] { "runtime_error", "worker_error" });
    }

    [Fact]
    public async Task ForbiddenApi_IsRejectedAtCompileTime()
    {
        var r = (await Run("System.IO.File.ReadAllText(\"/etc/passwd\");"))!;
        Assert.Equal("compile_error", r.Status);
    }

    [Fact]
    public async Task UnknownLevel_ReturnsNull() =>
        Assert.Null(await Service.RunAsync(new RunRequest("nope", "Drone.Harvest();"), CancellationToken.None));

    [Fact]
    public void Migrations_AreEmbedded()
    {
        var m = MigrationRunner.LoadMigrations();
        Assert.Contains(m, x => x.Name == "0001_init" && x.Sql.Contains("CREATE TABLE game_saves"));
    }
}
