using Greenbyte.Domain;
using Greenbyte.GameEngine;

namespace Greenbyte.Tests;

public class Phase4Tests
{
    private static Simulation Custom(Action<World> setup, int energy = 50)
    {
        var w = new World(4, 4);
        w.Robot.MaxEnergy = 50;
        w.Robot.Energy = energy;
        setup(w);
        return new Simulation(w, 200);
    }

    private static Plant Ripe(string crop = "Wheat") =>
        new() { Crop = crop, GrowthNeeded = Crops.All[crop].GrowthNeeded, Growth = Crops.All[crop].GrowthNeeded };

    private static Simulation Level02() => new(Levels.Find(Levels.MillId)!.CreateWorld(), 500);

    // ---- почвы и препятствия ----
    [Theory]
    [InlineData(Terrain.Water)]
    [InlineData(Terrain.Tree)]
    [InlineData(Terrain.Rock)]
    public void ImpassableTerrain_BlocksMovement(Terrain terrain)
    {
        var sim = Custom(w => w.Cells[1, 0].Terrain = terrain);
        Assert.False(sim.MoveForward());
        Assert.Equal(50, sim.Energy);
    }

    [Fact]
    public void FertileSoil_GivesBonusYield()
    {
        var sim = Custom(w => { w.Cells[0, 0].Terrain = Terrain.Fertile; w.Cells[0, 0].Plant = Ripe(); });
        Assert.True(sim.Harvest());
        Assert.Equal(2, sim.Count("Wheat"));
    }

    [Fact]
    public void Sand_MakesWaterLastHalfAsLong()
    {
        var sim = Custom(w => { w.Cells[0, 0].Terrain = Terrain.Sand; w.Cells[0, 0].Plant = new Plant { Crop = "Wheat", GrowthNeeded = 4 }; });
        sim.Water();
        for (var i = 0; i < 6; i++) sim.TurnLeft();
        Assert.False(sim.CanHarvest());
        Assert.Equal(2, sim.World.Cells[0, 0].Plant!.Growth);
    }

    [Fact]
    public void Soil_WaterLastsFullDuration()
    {
        var sim = Custom(w => w.Cells[0, 0].Plant = new Plant { Crop = "Wheat", GrowthNeeded = 4 });
        sim.Water();
        for (var i = 0; i < 3; i++) sim.TurnLeft();
        Assert.True(sim.CanHarvest());
    }

    [Fact]
    public void CannotPlantOnWaterTreeOrStructure()
    {
        var sim = Custom(w => { w.Cells[0, 0].Structure = Structure.Mill; w.Robot.Inventory["WheatSeed"] = 1; });
        Assert.False(sim.Plant("Wheat"));
        Assert.Equal("cell_occupied", sim.Events[^1].Reason);
    }

    // ---- культуры ----
    [Fact]
    public void Catalog_HasFiveCrops_AndEachCanBePlanted()
    {
        Assert.Equal(5, Crops.All.Count);
        foreach (var crop in Crops.All.Keys)
        {
            var sim = Custom(w => w.Robot.Inventory[Items.SeedOf(crop)] = 1);
            Assert.True(sim.Plant(crop), crop);
        }
    }

    [Fact]
    public void Plant_WithoutSeeds_Fails()
    {
        var sim = Custom(_ => { });
        Assert.False(sim.Plant("Carrot"));
        Assert.Equal("no_seeds", sim.Events[^1].Reason);
    }

    [Fact]
    public void DifferentCrops_HaveDifferentYield()
    {
        var sim = Custom(w => w.Cells[0, 0].Plant = Ripe("Pumpkin"));
        sim.Harvest();
        Assert.Equal(3, sim.Count("Pumpkin"));
    }

    // ---- удобрения и сканирование ----
    [Fact]
    public void Fertilizer_DoublesGrowthSpeed()
    {
        var sim = Custom(w =>
        {
            w.Cells[0, 0].Plant = new Plant { Crop = "Wheat", GrowthNeeded = 4 };
            w.Robot.Inventory[Items.Fertilizer] = 1;
        });
        Assert.True(sim.Fertilize());
        sim.Water();
        sim.TurnLeft();
        Assert.True(sim.CanHarvest());
        Assert.Equal(0, sim.Count(Items.Fertilizer));
        Assert.Equal(EnergyCosts.Fertilize + EnergyCosts.Water, sim.EnergySpent);
    }

    [Fact]
    public void Fertilize_Fails_WithoutFertilizerOrTwice()
    {
        var sim = Custom(w => w.Cells[0, 0].Plant = new Plant { Crop = "Wheat", GrowthNeeded = 4 });
        Assert.False(sim.Fertilize());
        Assert.Equal("no_fertilizer", sim.Events[^1].Reason);

        var sim2 = Custom(w =>
        {
            w.Cells[0, 0].Plant = new Plant { Crop = "Wheat", GrowthNeeded = 4 };
            w.Robot.Inventory[Items.Fertilizer] = 2;
        });
        Assert.True(sim2.Fertilize());
        Assert.False(sim2.Fertilize());
        Assert.Equal("already_fertilized", sim2.Events[^1].Reason);
    }

    [Fact]
    public void Scan_CostsEnergy_AndDescribesCell()
    {
        var sim = Custom(w => { w.Cells[0, 0].Terrain = Terrain.Fertile; w.Cells[0, 0].Plant = Ripe("Carrot"); });
        var info = sim.Scan();
        Assert.NotNull(info);
        Assert.Equal("Fertile", info!.Terrain);
        Assert.Equal("Carrot", info.Crop);
        Assert.True(info.IsRipe);
        Assert.Equal(49, sim.Energy);
    }

    [Fact]
    public void Scan_WithoutEnergy_ReturnsNull()
    {
        var sim = Custom(_ => { }, energy: 0);
        Assert.Null(sim.Scan());
    }

    // ---- производство, склад, заказы ----
    [Fact]
    public void FullChain_FieldMillWarehouseOrder_Completes()
    {
        var level = Levels.Find(Levels.MillId)!;
        var sim = new Simulation(level.CreateWorld(), level.MaxCommands);
        for (var i = 0; i < 4; i++) { sim.MoveForward(); sim.Harvest(); }
        sim.MoveForward(); sim.Process(); sim.Process();
        sim.MoveForward(); sim.MoveForward(); sim.Deposit(); sim.Deliver();

        Assert.Equal(40, sim.Credits);
        Assert.Equal(1, sim.World.OrdersCompleted);
        Assert.True(sim.World.Orders[0].Done);
        Assert.Equal(0, sim.World.Warehouse["Flour"]);

        var ev = Evaluator.Evaluate(level, sim, Array.Empty<VariantResult>());
        Assert.True(ev.GoalMet);
        Assert.Equal(15, ev.Commands);
        Assert.Equal(21, ev.EnergySpent);
        Assert.Equal(100, ev.Score);
    }

    [Fact]
    public void StarterCode_AloneDoesNotCompleteLevel2()
    {
        var level = Levels.Find(Levels.MillId)!;
        var sim = new Simulation(level.CreateWorld(), level.MaxCommands);
        sim.MoveForward(); sim.Harvest();
        Assert.False(Evaluator.Evaluate(level, sim, Array.Empty<VariantResult>()).GoalMet);
    }

    [Fact]
    public void StructureActions_FailAwayFromTheirStructure()
    {
        var sim = Level02();
        Assert.False(sim.Process());
        Assert.Equal("not_at_mill", sim.Events[^1].Reason);
        Assert.False(sim.Deposit());
        Assert.Equal("not_at_warehouse", sim.Events[^1].Reason);
        Assert.False(sim.Deliver());
        Assert.False(sim.Recharge());
        Assert.Equal("not_at_charger", sim.Events[^1].Reason);
    }

    [Fact]
    public void Process_NeedsIngredients()
    {
        var sim = Custom(w => w.Cells[0, 0].Structure = Structure.Mill);
        Assert.False(sim.Process());
        Assert.Equal("nothing_to_process", sim.Events[^1].Reason);
    }

    [Fact]
    public void Deposit_KeepsSeedsAndFertilizer()
    {
        var sim = Custom(w =>
        {
            w.Cells[0, 0].Structure = Structure.Warehouse;
            w.Robot.Inventory["Wheat"] = 3;
            w.Robot.Inventory["WheatSeed"] = 2;
            w.Robot.Inventory[Items.Fertilizer] = 1;
        });
        Assert.True(sim.Deposit());
        Assert.Equal(3, sim.World.Warehouse["Wheat"]);
        Assert.Equal(2, sim.Count("WheatSeed"));
        Assert.Equal(1, sim.Count(Items.Fertilizer));
        Assert.Equal(0, sim.InventoryCount);
    }

    [Fact]
    public void Deliver_RequiresEnoughStock()
    {
        var sim = Custom(w =>
        {
            w.Cells[0, 0].Structure = Structure.Warehouse;
            w.Warehouse["Flour"] = 1;
            w.Orders.Add(new Order { Id = "o", Item = "Flour", Quantity = 2, RewardCredits = 10 });
        });
        Assert.False(sim.Deliver());
        Assert.Equal("no_order_ready", sim.Events[^1].Reason);
        Assert.Equal(0, sim.Credits);
    }

    [Fact]
    public void Recharge_RestoresEnergyOnlyAtCharger()
    {
        var sim = Custom(w => w.Cells[0, 0].Structure = Structure.Charger, energy: 10);
        Assert.True(sim.Recharge());
        Assert.Equal(50, sim.Energy);
        Assert.Equal(40, sim.Events[^1].Amount);
        Assert.False(sim.Recharge());
        Assert.Equal("already_full", sim.Events[^1].Reason);
    }

    [Fact]
    public void Level2_IsDeterministic()
    {
        static string Run()
        {
            var sim = Level02();
            for (var i = 0; i < 4; i++) { sim.MoveForward(); sim.Harvest(); }
            sim.MoveForward(); sim.Process(); sim.Process();
            sim.MoveForward(); sim.MoveForward(); sim.Deposit(); sim.Deliver();
            return System.Text.Json.JsonSerializer.Serialize(sim.Events, GreenbyteJson.Options);
        }
        Assert.Equal(Run(), Run());
    }
}
