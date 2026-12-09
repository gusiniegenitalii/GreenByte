using Greenbyte.Domain;
using Greenbyte.GameEngine;

namespace Greenbyte.Tests;

public class SimulationTests
{
    private static Simulation New(int max = 100) => new(Levels.Find(Levels.FirstId)!.CreateWorld(), max);

    [Fact]
    public void MoveForward_MovesEastAndSpendsEnergy()
    {
        var sim = New();
        Assert.True(sim.MoveForward());
        Assert.Equal(1, sim.World.Robot.X);
        Assert.Equal(49, sim.Energy);
    }

    [Fact]
    public void MoveIntoWall_FailsWithoutSpendingEnergy()
    {
        var sim = New();
        Assert.True(sim.TurnLeft());              // East -> North
        sim.TurnLeft();                           // North -> West
        Assert.False(sim.MoveForward());          // x = -1
        Assert.Equal(50, sim.Energy);
        Assert.Equal("blocked", sim.Events[^1].Reason);
    }

    [Fact]
    public void Harvest_RipeWheat_AddsToInventory()
    {
        var sim = New();
        sim.MoveForward();
        Assert.True(sim.CanHarvest());
        Assert.True(sim.Harvest());
        Assert.Equal(1, sim.InventoryCount);
        Assert.False(sim.CanHarvest());
    }

    [Fact]
    public void Harvest_EmptyCell_Fails()
    {
        var sim = New();
        Assert.False(sim.Harvest());
        Assert.Equal("nothing_to_harvest", sim.Events[^1].Reason);
    }

    [Fact]
    public void SamplePlan_CompletesLevel()
    {
        var level = Levels.Find(Levels.FirstId)!;
        var sim = new Simulation(level.CreateWorld(), level.MaxCommands);
        sim.MoveForward(); sim.Harvest(); sim.MoveForward(); sim.Harvest();

        var ev = Evaluator.Evaluate(level, sim, Array.Empty<VariantResult>());
        Assert.True(ev.GoalMet);
        Assert.Equal(100, ev.Score);
    }

    [Fact]
    public void PlantWaterGrow_ReachesRipe()
    {
        var sim = New();
        sim.TurnRight(); sim.MoveForward();       // (0,4) — свободная земля
        Assert.True(sim.Plant("Wheat"));
        Assert.True(sim.Water());
        for (var i = 0; i < 4; i++) sim.TurnLeft();
        Assert.True(sim.CanHarvest());
        Assert.Contains(sim.Events, e => e.Type == "grow" && e.Stage == 2);
    }

    [Fact]
    public void CommandLimit_Throws()
    {
        var sim = New(max: 3);
        sim.TurnLeft(); sim.TurnLeft(); sim.TurnLeft();
        Assert.Throws<CommandLimitExceededException>(() => sim.TurnLeft());
    }

    [Fact]
    public void Simulation_IsDeterministic()
    {
        static string Run()
        {
            var sim = New();
            sim.MoveForward(); sim.Harvest(); sim.TurnRight(); sim.MoveForward(); sim.Plant("Wheat"); sim.Water();
            return System.Text.Json.JsonSerializer.Serialize(sim.Events, GreenbyteJson.Options);
        }
        Assert.Equal(Run(), Run());
    }
}
