using Greenbyte.Compiler;
using Greenbyte.Domain;
using Greenbyte.GameEngine;

namespace Greenbyte.Tests;

public class MissionCatalogTests
{
    [Fact]
    public void Catalog_Has20To25Missions_CoveringStages1To5()
    {
        Assert.True(Levels.List.Count is >= 20 and <= 25, $"count = {Levels.List.Count}");
        foreach (var stage in new[] { 1, 2, 3, 4, 5 })
            Assert.Contains(Levels.List, l => l.Stage == stage);
    }

    [Fact]
    public void Ids_AreUnique_AndStagesNeverGoBack()
    {
        Assert.Equal(Levels.List.Count, Levels.List.Select(l => l.Id).Distinct().Count());
        for (var i = 1; i < Levels.List.Count; i++)
            Assert.True(Levels.List[i].Stage >= Levels.List[i - 1].Stage, Levels.List[i].Id);
    }

    [Fact]
    public void EveryMission_HasLearningContent()
    {
        foreach (var l in Levels.List)
        {
            Assert.True(l.Dialog.Count >= 2, $"{l.Id}: dialog");
            Assert.True(l.Hints.Count >= 3, $"{l.Id}: hints");
            Assert.True(l.Xp > 0 && l.Difficulty is >= 1 and <= 3, $"{l.Id}: xp/difficulty");
            Assert.True(l.OptimalCommands > 0 && l.OptimalEnergy > 0, $"{l.Id}: optimal");
            Assert.True(!string.IsNullOrWhiteSpace(l.StarterCode) && !string.IsNullOrWhiteSpace(l.Description), $"{l.Id}: texts");
        }
    }

    [Fact]
    public void EveryNewConstruct_IsIntroducedWithAConceptCard()
    {
        // карточка с объяснением обязательна для миссий, где вводится новая конструкция (ТЗ, п. 5)
        foreach (var id in new[] { "level-01", "level-04", "level-06", "level-07", "level-08", "level-09", "level-10",
                                   "level-11", "level-12", "level-14", "level-16", "level-17", "level-18", "level-19",
                                   "level-20", "level-21", "level-23", "level-24" })
            Assert.NotNull(Levels.Find(id)!.Concept);
    }

    [Fact]
    public void AllWorlds_AreValid_AndGoalIsNotAlreadyMet()
    {
        foreach (var l in Levels.List)
        {
            var worlds = new List<(string Name, World World)> { ("primary", l.CreateWorld()) };
            worlds.AddRange(l.Variants.Select(v => (v.Name, v.Create())));

            foreach (var (name, w) in worlds)
            {
                var r = w.Robot;
                Assert.True(w.InBounds(r.X, r.Y), $"{l.Id}/{name}: robot out of bounds");
                Assert.True(w.Cells[r.X, r.Y].IsPassable, $"{l.Id}/{name}: robot on impassable cell");
                Assert.True(r.Energy > 0 && r.MaxEnergy >= r.Energy, $"{l.Id}/{name}: energy");
                Assert.False(l.Goal.Measure(new Simulation(w, 1)).Met, $"{l.Id}/{name}: goal met before the first command");
            }
        }
    }

    [Fact]
    public void Missions_WithVariants_AreFromStage2()
    {
        // ранние этапы оценивают только изученное: без скрытых вариантов (ТЗ, раздел 12)
        foreach (var l in Levels.List.Where(l => l.Stage == 1))
            Assert.Equal(0, l.Variants.Count);
    }

    [Fact]
    public void MapBuilder_RejectsBadMaps()
    {
        Assert.Throws<ArgumentException>(() => MapBuilder.Build(new[] { "..", "..." }));
        Assert.Throws<ArgumentException>(() => MapBuilder.Build(new[] { ".." }));          // нет робота
        Assert.Throws<ArgumentException>(() => MapBuilder.Build(new[] { ">>" }));          // два робота
        Assert.Throws<ArgumentException>(() => MapBuilder.Build(new[] { ">?" }));          // неизвестный символ
    }

    [Fact]
    public void MapBuilder_BuildsPlantsAndStructures()
    {
        var w = MapBuilder.Build(new[] { "]WwMH" }, new MapOptions(Energy: 7));
        Assert.Equal(Structure.Charger, w.Cells[0, 0].Structure);
        Assert.Equal(2, w.Cells[1, 0].Plant!.Stage);
        Assert.Equal(1, w.Cells[2, 0].Plant!.Stage);
        Assert.Equal(Structure.Mill, w.Cells[3, 0].Structure);
        Assert.Equal(7, w.Robot.Energy);
        Assert.Equal(50, w.Robot.MaxEnergy);
    }
}
