using Greenbyte.Domain;

namespace Greenbyte.GameEngine;

public readonly record struct GoalState(bool Met, int Progress, int Target);

/// <summary>Цель миссии: проверяется по состоянию мира, а не по тексту программы.</summary>
public sealed record Goal(string Text, Func<Simulation, GoalState> Measure);

public static class Goals
{
    private static GoalState S(bool met, int progress, int target) => new(met, Math.Min(progress, target), target);

    /// <summary>Накопленный сбор культуры не меньше n.</summary>
    public static Goal Harvest(string crop, int n, string text) => new(text, sim =>
    {
        var h = sim.World.HarvestedTotal.GetValueOrDefault(crop);
        return S(h >= n, h, n);
    });

    /// <summary>Собрать ровно n штук (всех культур вместе), не вырвав ни одного ростка.</summary>
    public static Goal HarvestExactly(int n, string text) => new(text, sim =>
    {
        var h = sim.World.HarvestedTotal.Values.Sum();
        return S(h == n && sim.World.Uprooted == 0, h, n);
    });

    /// <summary>Собрать всё созревшее и не вырвать ни одного ростка.</summary>
    public static Goal ClearRipe(string text) => new(text, sim =>
    {
        var ripeLeft = RipeCount(sim.World);
        var done = sim.InitialRipe - ripeLeft;
        return S(ripeLeft == 0 && sim.World.Uprooted == 0, done, sim.InitialRipe);
    });

    /// <summary>Каждое растение обработано: созревшее собрано, неспелое полито. Ростки не вырваны.</summary>
    public static Goal HarvestOrWater(string text) => new(text, sim =>
    {
        var handled = sim.World.HarvestedTotal.Values.Sum() + WateredUnripeCount(sim.World);
        return S(handled >= sim.InitialPlants && sim.World.Uprooted == 0, handled, sim.InitialPlants);
    });

    /// <summary>Собрать минимум n штук одной культуры и ни одной штуки других; ростки не вырваны.</summary>
    public static Goal HarvestOnly(string crop, int n, string text) => new(text, sim =>
    {
        var h = sim.World.HarvestedTotal.GetValueOrDefault(crop);
        var others = sim.World.HarvestedTotal.Where(kv => kv.Key != crop).Sum(kv => kv.Value);
        return S(h >= n && others == 0 && sim.World.Uprooted == 0, h, n);
    });

    /// <summary>Посажено и полито не меньше n растений.</summary>
    public static Goal PlantedAndWatered(int n, string text) => new(text, sim =>
    {
        var c = WateredUnripeCount(sim.World);
        return S(c >= n, c, n);
    });

    /// <summary>Посажено не меньше need[культура] растений каждой культуры.</summary>
    public static Goal PlantedAtLeast(IReadOnlyDictionary<string, int> need, string text) => new(text, sim =>
    {
        var progress = need.Sum(kv => Math.Min(sim.World.PlantedTotal.GetValueOrDefault(kv.Key), kv.Value));
        var target = need.Values.Sum();
        return S(need.All(kv => sim.World.PlantedTotal.GetValueOrDefault(kv.Key) >= kv.Value), progress, target);
    });

    /// <summary>Посажено ровно столько, сколько указано (не больше!).</summary>
    public static Goal PlantedExactly(IReadOnlyDictionary<string, int> need, string text) => new(text, sim =>
    {
        var progress = need.Sum(kv => Math.Min(sim.World.PlantedTotal.GetValueOrDefault(kv.Key), kv.Value));
        var exact = need.All(kv => sim.World.PlantedTotal.GetValueOrDefault(kv.Key) == kv.Value)
                    && sim.World.PlantedTotal.Keys.All(need.ContainsKey);
        return S(exact, progress, need.Values.Sum());
    });

    /// <summary>На каждой пахотной клетке ряда y растёт растение.</summary>
    public static Goal RowPlanted(int y, string text) => new(text, sim =>
    {
        var cells = Enumerable.Range(0, sim.World.Width).Select(x => sim.World.Cells[x, y]).Where(c => c.IsArable).ToList();
        var planted = cells.Count(c => c.Plant is not null);
        return S(planted == cells.Count && cells.Count > 0, planted, cells.Count);
    });

    /// <summary>Засеяна каждая пахотная клетка карты.</summary>
    public static Goal AllPlanted(string text) => new(text, sim =>
    {
        var cells = sim.World.Cells.Cast<Cell>().Where(c => c.IsArable).ToList();
        var planted = cells.Count(c => c.Plant is not null);
        return S(planted == cells.Count && cells.Count > 0, planted, cells.Count);
    });

    /// <summary>Ряд y засеян указанной культурой.</summary>
    public static Goal RowsCrops(IReadOnlyDictionary<int, string> rowCrops, string text) => new(text, sim =>
    {
        var total = 0;
        var ok = 0;
        foreach (var (y, crop) in rowCrops)
            for (var x = 0; x < sim.World.Width; x++)
            {
                var c = sim.World.Cells[x, y];
                if (!c.IsArable) continue;
                total++;
                if (c.Plant?.Crop == crop) ok++;
            }
        return S(total > 0 && ok == total, ok, total);
    });

    /// <summary>Ряд to повторяет культуры ряда from клетка в клетку; лишнего не посажено.</summary>
    public static Goal RowCopied(int from, int to, string text) => new(text, sim =>
    {
        var total = 0;
        var ok = 0;
        for (var x = 0; x < sim.World.Width; x++)
        {
            var crop = sim.World.Cells[x, from].Plant?.Crop;
            if (crop is null) continue;
            total++;
            if (sim.World.Cells[x, to].Plant?.Crop == crop) ok++;
        }
        var planted = sim.World.PlantedTotal.Values.Sum();
        return S(total > 0 && ok == total && planted == total && sim.World.Uprooted == 0, ok, total);
    });

    /// <summary>В ряду to посажено по одному растению каждой культуры из all, которой нет в ряду from.</summary>
    public static Goal MissingPlanted(int from, int to, IReadOnlyList<string> all, string text) => new(text, sim =>
    {
        HashSet<string> CropsIn(int y) => Enumerable.Range(0, sim.World.Width)
            .Select(x => sim.World.Cells[x, y].Plant?.Crop).OfType<string>().ToHashSet();

        var missing = all.Except(CropsIn(from)).ToList();
        var added = CropsIn(to);
        var ok = missing.Count(added.Contains);
        var planted = sim.World.PlantedTotal.Values.Sum();
        return S(missing.Count > 0 && ok == missing.Count && planted == missing.Count && sim.World.Uprooted == 0,
            ok, missing.Count);
    });

    public static Goal Orders(int n, string text) => new(text, sim =>
        S(sim.World.OrdersCompleted >= n, sim.World.OrdersCompleted, n));

    // ---- вспомогательные подсчёты ----
    private static IEnumerable<Plant> AllPlants(World w) =>
        w.Cells.Cast<Cell>().Where(c => c.Plant is not null).Select(c => c.Plant!);

    private static int RipeCount(World w) => AllPlants(w).Count(p => p.Stage == 2);
    private static int WateredUnripeCount(World w) => AllPlants(w).Count(p => p.WateredUnripe);
}
