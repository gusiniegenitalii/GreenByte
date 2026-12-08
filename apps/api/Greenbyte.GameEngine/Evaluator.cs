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
        var progress = level.Progress(sim);
        var met = progress >= level.GoalTarget;

        var completion = met ? 50.0 : 0.0;
        var efficiency = met ? 20.0 * Math.Min(1.0, (double)level.OptimalCommands / Math.Max(sim.CommandCount, 1)) : 0.0;
        var energy = met ? 15.0 * Math.Min(1.0, (double)level.OptimalEnergy / Math.Max(sim.EnergySpent, 1)) : 0.0;

        return new Evaluation(
            GoalMet: met,
            Progress: Math.Min(progress, level.GoalTarget),
            Goal: level.GoalTarget,
            Commands: sim.CommandCount,
            EnergySpent: sim.EnergySpent,
            Score: (int)Math.Round(completion + efficiency + energy),
            MaxScore: 85,
            Note: "Универсальность алгоритма (15%) пока не оценивается: нужны дополнительные тестовые карты.");
    }
}
