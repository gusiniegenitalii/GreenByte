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

        var world = level.CreateWorld();
        var sim = new Simulation(world, Math.Min(request.MaxCommands, level.MaxCommands));

        var assembly = Assembly.Load(Convert.FromBase64String(request.AssemblyBase64));
        var entry = assembly.EntryPoint ?? throw new InvalidOperationException("Program has no entry point.");

        Drone.Host = new SimulationHost(sim);

        var status = "completed";
        string? error = null;
        try
        {
            var args = entry.GetParameters().Length == 0 ? null : new object[] { Array.Empty<string>() };
            entry.Invoke(null, args);
        }
        catch (TargetInvocationException ex) when (ex.InnerException is CommandLimitExceededException limit)
        {
            status = "command_limit";
            error = limit.Message;
        }
        catch (TargetInvocationException ex)
        {
            status = "runtime_error";
            var inner = ex.InnerException ?? ex;
            error = $"{inner.GetType().Name}: {inner.Message}";
        }

        return new ExecutionResult(
            status, sim.Events.ToList(), world.ToSnapshot(), Evaluator.Evaluate(level, sim), error,
            new ExecutionStats(sim.CommandCount, sim.EnergySpent));
    }
}
