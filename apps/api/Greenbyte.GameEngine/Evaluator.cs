using Greenbyte.Domain;

namespace Greenbyte.GameEngine;

/// <summary>
/// Оценка по ТЗ п. 12: выполнение 50, действия 20, энергия 15, универсальность 15 (итого 100).
/// Универсальность — доля скрытых тестовых вариантов поля, на которых программа достигает цели.
/// Оценивается результат в симуляции, а не текст программы.
/// </summary>
public static class Evaluator
{
    public const int MaxScore = 100;

    public static Evaluation Evaluate(Level level, Simulation primary, IReadOnlyList<VariantResult> variants)
    {
        var state = level.Goal.Measure(primary);

        var completion = state.Met ? 50.0 : 0.0;
        var efficiency = state.Met ? 20.0 * Math.Min(1.0, (double)level.OptimalCommands / Math.Max(primary.CommandCount, 1)) : 0.0;
        var energy = state.Met ? 15.0 * Math.Min(1.0, (double)level.OptimalEnergy / Math.Max(primary.EnergySpent, 1)) : 0.0;

        var universality = 0.0;
        if (state.Met)
        {
            var total = 1 + variants.Count;
            var passed = 1 + variants.Count(v => v.Passed);
            universality = 15.0 * passed / total;
        }

        var breakdown = new ScoreBreakdown(
            (int)Math.Round(completion), (int)Math.Round(efficiency),
            (int)Math.Round(energy), (int)Math.Round(universality));

        return new Evaluation(
            GoalMet: state.Met,
            Progress: state.Progress,
            Goal: state.Target,
            Commands: primary.CommandCount,
            EnergySpent: primary.EnergySpent,
            Score: breakdown.Completion + breakdown.Efficiency + breakdown.Energy + breakdown.Universality,
            MaxScore: MaxScore,
            Breakdown: breakdown,
            Variants: variants);
    }
}
