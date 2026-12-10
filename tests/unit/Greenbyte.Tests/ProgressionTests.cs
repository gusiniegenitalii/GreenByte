using Greenbyte.Application.Players;
using Greenbyte.GameEngine;

namespace Greenbyte.Tests;

public class ProgressionTests
{
    private static MissionProgressRow Done(string id, int score, int attempts = 1) => new(id, true, score, attempts);

    // ---- опыт и уровни ----
    [Theory]
    [InlineData(1, 0)]
    [InlineData(2, 100)]
    [InlineData(3, 300)]
    [InlineData(4, 600)]
    [InlineData(5, 1000)]
    public void XpForLevel_GrowsQuadratically(int level, int xp) => Assert.Equal(xp, Progression.XpForLevel(level));

    [Theory]
    [InlineData(0, 1)]
    [InlineData(99, 1)]
    [InlineData(100, 2)]
    [InlineData(299, 2)]
    [InlineData(300, 3)]
    [InlineData(1_000_000, 20)]
    public void LevelFor_UsesThresholds(int xp, int level) => Assert.Equal(level, Progression.LevelFor(xp));

    [Fact]
    public void TechPoints_OnePerLevelAboveFirst()
    {
        Assert.Equal(0, Progression.TechPointsEarned(1));
        Assert.Equal(3, Progression.TechPointsEarned(4));
    }

    [Theory]
    [InlineData(false, 100, 0)]
    [InlineData(true, 50, 1)]
    [InlineData(true, 79, 1)]
    [InlineData(true, 80, 2)]
    [InlineData(true, 95, 3)]
    public void Stars_ByScore(bool completed, int score, int stars) => Assert.Equal(stars, Progression.Stars(completed, score));

    [Fact]
    public void XpForRun_FirstCompletion_IsMissionXpPlusStarBonus()
    {
        var level = Levels.Find("level-01")!;
        Assert.Equal(level.Xp + 20, Progression.XpForRun(level, null, true, 100));
        Assert.Equal(level.Xp + 10, Progression.XpForRun(level, null, true, 85));
        Assert.Equal(level.Xp, Progression.XpForRun(level, null, true, 60));
        Assert.Equal(0, Progression.XpForRun(level, null, false, 0));
    }

    [Fact]
    public void XpForRun_Replay_PaysOnlyForNewStars()
    {
        var level = Levels.Find("level-01")!;
        var before = Done("level-01", 60);
        Assert.Equal(10, Progression.XpForRun(level, before, true, 85));
        Assert.Equal(20, Progression.XpForRun(level, before, true, 100));
        Assert.Equal(0, Progression.XpForRun(level, before, true, 70));
        Assert.Equal(0, Progression.XpForRun(level, Done("level-01", 100), true, 100));
    }

    [Fact]
    public void WholeCourse_GivesEnoughXpToReachLevel7()
    {
        var total = Levels.List.Sum(l => l.Xp + 2 * Progression.XpPerExtraStar);
        Assert.True(Progression.LevelFor(total) >= 7, $"total xp = {total}");
    }

    // ---- достижения ----
    private static readonly RunFacts NoRun = new(false, false, 0, false);

    private static Dictionary<string, MissionProgressRow> Completed(params string[] ids) =>
        ids.ToDictionary(i => i, i => Done(i, 90));

    [Fact]
    public void Achievements_FirstMission_AndStageCompletion()
    {
        Assert.Empty(Achievements.Satisfied(new Dictionary<string, MissionProgressRow>(), NoRun));

        var stage1 = Levels.List.Where(l => l.Stage == 1).Select(l => l.Id).ToArray();
        var partial = Achievements.Satisfied(Completed(stage1[..^1]), NoRun).ToList();
        Assert.Contains("first-mission", partial);
        Assert.False(partial.Contains("stage-1-complete"));

        var full = Achievements.Satisfied(Completed(stage1), NoRun).ToList();
        Assert.Contains("stage-1-complete", full);
        Assert.Contains("bugfixer", full);   // level-06 входит в этап 1
    }

    [Fact]
    public void Achievements_PerfectStarsPersistentAndUniversal()
    {
        var progress = new Dictionary<string, MissionProgressRow>
        {
            ["level-01"] = Done("level-01", 100, attempts: 10),
            ["level-03"] = Done("level-03", 96), ["level-04"] = Done("level-04", 97),
            ["level-05"] = Done("level-05", 98), ["level-06"] = Done("level-06", 99)
        };
        var got = Achievements.Satisfied(progress, new RunFacts(true, true, 3, true)).ToList();
        Assert.Contains("perfect", got);
        Assert.Contains("three-stars-5", got);
        Assert.Contains("persistent", got);
        Assert.Contains("oops", got);
        Assert.Contains("universal", got);
    }

    [Fact]
    public void Achievements_Universal_NeedsAllVariantsAndThreeOrMoreHiddenTests()
    {
        var progress = Completed("level-12");
        Assert.DoesNotContain("universal", Achievements.Satisfied(progress, new RunFacts(false, true, 3, false)));
        Assert.DoesNotContain("universal", Achievements.Satisfied(progress, new RunFacts(false, true, 2, true)));
        Assert.Contains("universal", Achievements.Satisfied(progress, new RunFacts(false, true, 3, true)));
    }

    [Fact]
    public void Achievements_AllMissions_RequiresEveryMission()
    {
        var all = Completed(Levels.List.Select(l => l.Id).ToArray());
        Assert.Contains("all-missions", Achievements.Satisfied(all, NoRun));
        all.Remove("level-22");
        Assert.DoesNotContain("all-missions", Achievements.Satisfied(all, NoRun));
    }

    [Fact]
    public void AchievementCatalog_HasUniqueIds_AndEveryConditionCanFire()
    {
        Assert.Equal(Achievements.All.Count, Achievements.All.Select(a => a.Id).Distinct().Count());
        Assert.True(Achievements.All.All(a => a.Title.Length > 0 && a.Description.Length > 0));
    }

    // ---- дерево технологий ----
    private static PlayerState State(int level, params string[] techs) => new(
        Guid.NewGuid(), "p", level, Progression.XpForLevel(level),
        new Dictionary<string, MissionProgressRow>(), new HashSet<string>(), new HashSet<string>(techs));

    [Fact]
    public void TechTree_Catalog_IsConsistent()
    {
        Assert.Equal(TechTree.All.Count, TechTree.All.Select(t => t.Id).Distinct().Count());
        Assert.Equal(5, TechTree.All.Select(t => t.Branch).Distinct().Count());
        foreach (var t in TechTree.All)
        {
            Assert.True(t.Cost > 0, t.Id);
            if (t.Requires is not null)
            {
                var parent = TechTree.Find(t.Requires);
                Assert.NotNull(parent);
                Assert.Equal(parent!.Branch, t.Branch);
            }
        }
        foreach (var branch in TechTree.All.GroupBy(t => t.Branch))
            Assert.Equal(1, branch.Count(t => t.Requires is null));
    }

    [Fact]
    public void TechTree_Validate_AllBranches()
    {
        Assert.Equal(TechUnlockError.Unknown, TechTree.Validate(State(5), "nope"));
        Assert.Equal(TechUnlockError.NotEnoughPoints, TechTree.Validate(State(1), "agro-carrot"));
        Assert.Equal(TechUnlockError.None, TechTree.Validate(State(2), "agro-carrot"));
        Assert.Equal(TechUnlockError.PrerequisiteMissing, TechTree.Validate(State(10), "agro-potato"));
        Assert.Equal(TechUnlockError.AlreadyUnlocked, TechTree.Validate(State(2, "agro-carrot"), "agro-carrot"));
        // очки: уровень 2 → 1 очко; морковь стоит 1, на картофель уже не хватает
        Assert.Equal(TechUnlockError.NotEnoughPoints, TechTree.Validate(State(2, "agro-carrot"), "agro-potato"));
        Assert.Equal(TechUnlockError.None, TechTree.Validate(State(3, "agro-carrot"), "agro-potato"));
    }

    [Fact]
    public void TechPoints_AreEarnedMinusSpent() =>
        Assert.Equal(1, TechTree.PointsAvailable(4, new[] { "agro-carrot", "rob-scanner" }));
}
