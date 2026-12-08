using Greenbyte.Domain;

namespace Greenbyte.GameEngine;

/// <summary>
/// Оценка по ТЗ п. 12: выполнение 50, действия 20, энергия 15, универсальность 15.
/// Универсальность требует запуска на нескольких картах — пока не оценивается (MaxScore = 85).
/// </summary>
public static class Evaluator
{
    public static Evaluation Evaluate(Level level, Simulation sim)
    {
        var harvested = sim.World.Robot.Inventory.GetValueOrDefault(level.GoalCrop);
        var met = harvested >= level.GoalHarvest;

        var completion = met ? 50.0 : 0.0;
        var efficiency = met ? 20.0 * Math.Min(1.0, (double)level.OptimalCommands / Math.Max(sim.CommandCount, 1)) : 0.0;
        var energy = met ? 15.0 * Math.Min(1.0, (double)level.OptimalEnergy / Math.Max(sim.EnergySpent, 1)) : 0.0;

        return new Evaluation(
            GoalMet: met,
            Harvested: harvested,
            Goal: level.GoalHarvest,
            Commands: sim.CommandCount,
            EnergySpent: sim.EnergySpent,
            Score: (int)Math.Round(completion + efficiency + energy),
            MaxScore: 85,
            Note: "Универсальность алгоритма (15%) пока не оценивается: нужны дополнительные тестовые карты.");
    }
}
