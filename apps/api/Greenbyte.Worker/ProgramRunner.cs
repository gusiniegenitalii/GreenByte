using System.Reflection;
using Greenbyte.Domain;
using Greenbyte.GameEngine;
using Greenbyte.Sdk;

namespace Greenbyte.Worker;

/// <summary>Адаптер: методы Drone → Simulation. Единственный путь программы к миру.</summary>
internal sealed class SimulationHost(Simulation sim) : IDroneHost
{
    public bool MoveForward() => sim.MoveForward();
    public bool MoveBackward() => sim.MoveBackward();
    public bool TurnLeft() => sim.TurnLeft();
    public bool TurnRight() => sim.TurnRight();
    public bool Harvest() => sim.Harvest();
    public bool Plant(string crop) => sim.Plant(crop);
    public bool Water() => sim.Water();
    public bool Fertilize() => sim.Fertilize();
    public ScanInfo? Scan() => sim.Scan() is { } c
        ? new ScanInfo { Terrain = c.Terrain, Structure = c.Structure, Crop = c.Crop, Stage = c.Stage, IsRipe = c.IsRipe }
        : null;
    public bool Deposit() => sim.Deposit();
    public bool Process() => sim.Process();
    public bool Deliver() => sim.Deliver();
    public bool Recharge() => sim.Recharge();
    public bool CanHarvest() => sim.CanHarvest();
    public int Energy => sim.Energy;
    public int MaxEnergy => sim.MaxEnergy;
    public int Credits => sim.Credits;
    public int InventoryCount => sim.InventoryCount;
    public int Count(string item) => sim.Count(item);
}

public static class ProgramRunner
{
    public static ExecutionResult Run(ExecutionRequest request)
    {
        var level = Levels.Find(request.LevelId)
                    ?? throw new InvalidOperationException($"Unknown level '{request.LevelId}'.");

        var limit = Math.Min(request.MaxCommands, level.MaxCommands);
        var assembly = Assembly.Load(Convert.FromBase64String(request.AssemblyBase64));
        var entry = assembly.EntryPoint ?? throw new InvalidOperationException("Program has no entry point.");

        // 1. Основной (видимый игроку) прогон: из него берутся события для анимации.
        var world = level.CreateWorld();
        var sim = new Simulation(world, limit);
        var (status, error) = Invoke(entry, sim);

        // 2. Скрытые варианты поля — только если основной прогон достиг цели (экономим время).
        var variants = new List<VariantResult>();
        if (level.Goal.Measure(sim).Met)
        {
            foreach (var variant in level.Variants)
            {
                var vsim = new Simulation(variant.Create(), limit);
                var (vStatus, _) = Invoke(entry, vsim);
                variants.Add(new VariantResult(variant.Name, vStatus == "completed" && level.Goal.Measure(vsim).Met));
            }
        }

        return new ExecutionResult(
            status, sim.Events.ToList(), world.ToSnapshot(), Evaluator.Evaluate(level, sim, variants), error,
            new ExecutionStats(sim.CommandCount, sim.EnergySpent));
    }

    private static (string Status, string? Error) Invoke(MethodInfo entry, Simulation sim)
    {
        Drone.Host = new SimulationHost(sim);
        try
        {
            var args = entry.GetParameters().Length == 0 ? null : new object[] { Array.Empty<string>() };
            entry.Invoke(null, args);
            return ("completed", null);
        }
        catch (TargetInvocationException ex) when (ex.InnerException is CommandLimitExceededException limit)
        {
            return ("command_limit", limit.Message);
        }
        catch (TargetInvocationException ex)
        {
            var inner = ex.InnerException ?? ex;
            return ("runtime_error", $"{inner.GetType().Name}: {inner.Message}");
        }
    }
}
