using Greenbyte.Domain;
using Greenbyte.GameEngine;

namespace Greenbyte.Tests;

public class Phase5EngineTests
{
    private static Simulation Row(string row, MapOptions? o = null) =>
        new(MapBuilder.Build(new[] { row }, o), 200);

    // ---- вырывание ростков ----
    [Fact]
    public void Harvest_OnUnripePlant_UprootsIt_AndSpendsNoEnergy()
    {
        var sim = Row(">w");
        sim.MoveForward();
        Assert.False(sim.Harvest());
        Assert.Null(sim.World.Cells[1, 0].Plant);
        Assert.Equal(1, sim.World.Uprooted);
        Assert.Equal(49, sim.Energy);   // потрачена только энергия шага
        Assert.Contains(sim.Events, e => e.Type == "uproot" && e.Crop == "Wheat");
        Assert.Equal("not_ripe", sim.Events[^1].Reason);
    }

    [Fact]
    public void CanHarvest_IsFalse_ForUnripe_AndHarvestOfRipeDoesNotUproot()
    {
        var sim = Row(">wW");
        sim.MoveForward();
        Assert.False(sim.CanHarvest());
        sim.MoveForward();
        Assert.True(sim.CanHarvest());
        Assert.True(sim.Harvest());
        Assert.Equal(0, sim.World.Uprooted);
    }

    // ---- цели ----
    [Fact]
    public void ClearRipe_FailsAfterUproot_AndPassesWhenAllRipeCollectedCleanly()
    {
        var clean = Row(">WwW");
        for (var i = 0; i < 3; i++) { clean.MoveForward(); if (clean.CanHarvest()) clean.Harvest(); }
        Assert.True(Goals.ClearRipe("x").Measure(clean).Met);

        var dirty = Row(">WwW");
        for (var i = 0; i < 3; i++) { dirty.MoveForward(); dirty.Harvest(); }
        Assert.False(Goals.ClearRipe("x").Measure(dirty).Met);
    }

    [Fact]
    public void HarvestExactly_RejectsTooManyAndTooFew()
    {
        var goal = Goals.HarvestExactly(2, "x");
        var s = Row(">WWW");
        s.MoveForward(); s.Harvest();
        Assert.False(goal.Measure(s).Met);
        s.MoveForward(); s.Harvest();
        Assert.True(goal.Measure(s).Met);
        s.MoveForward(); s.Harvest();
        Assert.False(goal.Measure(s).Met);
    }

    [Fact]
    public void HarvestOnly_FailsWhenAnotherCropIsCollected()
    {
        var goal = Goals.HarvestOnly("Carrot", 1, "x");
        var ok = Row(">C");
        ok.MoveForward(); ok.Harvest();
        Assert.True(goal.Measure(ok).Met);

        var wrong = Row(">CW");
        wrong.MoveForward(); wrong.Harvest(); wrong.MoveForward(); wrong.Harvest();
        Assert.False(goal.Measure(wrong).Met);
    }

    [Fact]
    public void HarvestOrWater_CountsWateredSproutsEvenIfTheyRipenLater()
    {
        var sim = Row(">Ww");
        sim.MoveForward(); sim.Harvest();
        sim.MoveForward(); sim.Water();
        for (var i = 0; i < 6; i++) sim.TurnLeft();      // росток успевает созреть
        Assert.True(Goals.HarvestOrWater("x").Measure(sim).Met);
    }

    [Fact]
    public void PlantedExactly_RejectsOverplanting()
    {
        var need = new Dictionary<string, int> { ["Wheat"] = 2 };
        var sim = Row(">..", new MapOptions(Items: new Dictionary<string, int> { ["WheatSeed"] = 5 }));
        sim.Plant("Wheat"); sim.MoveForward(); sim.Plant("Wheat");
        Assert.True(Goals.PlantedExactly(need, "x").Measure(sim).Met);
        sim.MoveForward(); sim.Plant("Wheat");
        Assert.False(Goals.PlantedExactly(need, "x").Measure(sim).Met);
        Assert.True(Goals.PlantedAtLeast(need, "x").Measure(sim).Met);
    }

    [Fact]
    public void RowPlanted_AndAllPlanted_IgnoreRocks()
    {
        var sim = Row(">.#", new MapOptions(Items: new Dictionary<string, int> { ["WheatSeed"] = 5 }));
        sim.Plant("Wheat"); sim.MoveForward(); sim.Plant("Wheat");
        Assert.True(Goals.RowPlanted(0, "x").Measure(sim).Met);
        Assert.True(Goals.AllPlanted("x").Measure(sim).Met);
    }

    // ---- оценка ----
    [Fact]
    public void Evaluator_UniversalityScalesWithPassedVariants()
    {
        var level = Levels.Find("level-07")!;
        var sim = new Simulation(level.CreateWorld(), 500);
        for (var i = 0; i < 5; i++) { sim.MoveForward(); if (sim.CanHarvest()) sim.Harvest(); }

        var all = Evaluator.Evaluate(level, sim, new[] { new VariantResult("a", true), new VariantResult("b", true) });
        Assert.Equal(15, all.Breakdown.Universality);
        Assert.Equal(100, all.Score);

        var one = Evaluator.Evaluate(level, sim, new[] { new VariantResult("a", true), new VariantResult("b", false) });
        Assert.Equal(10, one.Breakdown.Universality);

        var none = Evaluator.Evaluate(level, sim, new[] { new VariantResult("a", false), new VariantResult("b", false) });
        Assert.Equal(5, none.Breakdown.Universality);
        Assert.Equal(90, none.Score);
    }

    [Fact]
    public void Evaluator_GivesZero_WhenGoalNotMet()
    {
        var level = Levels.Find("level-07")!;
        var sim = new Simulation(level.CreateWorld(), 500);
        var ev = Evaluator.Evaluate(level, sim, new[] { new VariantResult("a", true) });
        Assert.False(ev.GoalMet);
        Assert.Equal(0, ev.Score);
    }
}
