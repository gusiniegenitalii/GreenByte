using Greenbyte.Application;
using Greenbyte.Application.Players;
using Greenbyte.Compiler;
using Greenbyte.Domain;
using Greenbyte.GameEngine;
using Greenbyte.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;

namespace Greenbyte.IntegrationTests;

/// <summary>
/// Контракт хранилища игроков: одни и те же сценарии выполняются на InMemoryPlayerStore и на PostgresPlayerStore.
/// PostgreSQL-вариант запускается, когда задана переменная GREENBYTE_TEST_DB (строка подключения к пустой БД);
/// в CI она задана всегда (см. PostgresIsConfiguredInCi).
/// </summary>
public abstract class PlayerStoreContract
{
    /// <summary>null — хранилище недоступно в этой среде (тест пропускается).</summary>
    protected abstract IPlayerStore? CreateStore();
    protected virtual bool PersistsAcrossInstances => false;

    private static RunResponse Run(bool goalMet, int score, string status = "completed", bool uproot = false,
        int hidden = 0, bool allVariants = true)
    {
        var events = uproot
            ? new[] { new SimEvent(0, "uproot", 0, 0, Facing.East, 50) }
            : Array.Empty<SimEvent>();
        Evaluation? ev = status == "compile_error"
            ? null
            : new Evaluation(goalMet, goalMet ? 1 : 0, 1, 5, 6, goalMet ? score : 0, 100,
                new ScoreBreakdown(0, 0, 0, 0),
                Enumerable.Range(0, hidden).Select(i => new VariantResult($"v{i}", allVariants)).ToList());
        return new RunResponse(status, Array.Empty<CompilerDiagnostic>(), events, null, ev, null, null, Array.Empty<Advice>());
    }

    private static Level L(string id) => Levels.Find(id)!;

    private async Task<(PlayerService Service, Guid Id, string Token)> NewPlayer(IPlayerStore store)
    {
        var service = new PlayerService(store);
        var (account, token) = await service.RegisterGuestAsync(CancellationToken.None);
        return (service, account.Id, token);
    }

    [Fact]
    public async Task Register_CreatesALevel1Player_WithNoProgress()
    {
        if (CreateStore() is not { } store) return;
        var (service, id, _) = await NewPlayer(store);

        var me = (await service.GetMeAsync(id, default))!;
        Assert.Equal(1, me.Profile.Level);
        Assert.Equal(0, me.Profile.Experience);
        Assert.Equal(0, me.Profile.TechPointsAvailable);
        Assert.Equal(0, me.Progress.Count);
        Assert.Equal(0, me.Achievements.Count);
        Assert.True(me.Profile.Username.StartsWith("guest-"));
    }

    [Fact]
    public async Task Authenticate_AcceptsOnlyTheIssuedToken()
    {
        if (CreateStore() is not { } store) return;
        var (service, id, token) = await NewPlayer(store);

        Assert.Equal((true, (Guid?)id), await service.AuthenticateAsync("Bearer " + token, default));
        Assert.Equal((true, (Guid?)id), await service.AuthenticateAsync("bearer   " + token + " ", default));
        Assert.Equal((true, (Guid?)null), await service.AuthenticateAsync("Bearer " + token + "x", default));
        Assert.Equal((true, (Guid?)null), await service.AuthenticateAsync("Basic " + token, default));
        Assert.Equal((false, (Guid?)null), await service.AuthenticateAsync(null, default));
        Assert.Equal((false, (Guid?)null), await service.AuthenticateAsync("", default));
    }

    [Fact]
    public async Task TokensAreNotStoredInPlainText_AndAreUnique()
    {
        if (CreateStore() is not { } store) return;
        var service = new PlayerService(store);
        var (a, t1) = await service.RegisterGuestAsync(default);
        var (b, t2) = await service.RegisterGuestAsync(default);
        Assert.NotEqual(t1, t2);
        Assert.NotEqual(a.Id, b.Id);
        Assert.Equal(a.Id, await store.FindByTokenHashAsync(PlayerService.Hash(t1), default));
        Assert.Null(await store.FindByTokenHashAsync(t1, default));        // сам токен как хеш не подходит
        Assert.True(t1.Length >= 43);                                       // 256 бит в base64url
    }

    [Fact]
    public async Task FirstCompletion_AwardsXp_Stars_Achievements_AndOpensTheNextMission()
    {
        if (CreateStore() is not { } store) return;
        var (service, id, _) = await NewPlayer(store);

        var u = (await service.RecordRunAsync(id, L("level-01"), Run(true, 100), default))!;
        Assert.Equal(70, u.XpGained);                          // 50 за миссию + 20 за две лишние звезды
        Assert.Equal(3, u.Mission.Stars);
        Assert.Equal(1, u.Mission.Attempts);
        Assert.Equal("level-03", u.UnlockedMissionId);
        Assert.Contains(u.NewAchievements, a => a.Id == "first-mission");
        Assert.Contains(u.NewAchievements, a => a.Id == "perfect");

        var me = (await service.GetMeAsync(id, default))!;
        Assert.Equal(70, me.Profile.Experience);
        Assert.Equal(100, me.Progress.Single().BestScore);
    }

    [Fact]
    public async Task Replay_WithoutImprovement_GivesNoXp_AndAchievementsAreAwardedOnce()
    {
        if (CreateStore() is not { } store) return;
        var (service, id, _) = await NewPlayer(store);

        await service.RecordRunAsync(id, L("level-01"), Run(true, 100), default);
        var again = (await service.RecordRunAsync(id, L("level-01"), Run(true, 100), default))!;

        Assert.Equal(0, again.XpGained);
        Assert.Equal(2, again.Mission.Attempts);
        Assert.Empty(again.NewAchievements);
        Assert.Null(again.UnlockedMissionId);
        Assert.Equal(2, (await service.GetMeAsync(id, default))!.Achievements.Count);
    }

    [Fact]
    public async Task StarImprovements_PayOnlyTheDifference_AndBestScoreNeverDrops()
    {
        if (CreateStore() is not { } store) return;
        var (service, id, _) = await NewPlayer(store);

        Assert.Equal(50, (await service.RecordRunAsync(id, L("level-01"), Run(true, 60), default))!.XpGained);
        Assert.Equal(10, (await service.RecordRunAsync(id, L("level-01"), Run(true, 85), default))!.XpGained);
        Assert.Equal(10, (await service.RecordRunAsync(id, L("level-01"), Run(true, 97), default))!.XpGained);
        var worse = (await service.RecordRunAsync(id, L("level-01"), Run(true, 70), default))!;
        Assert.Equal(0, worse.XpGained);
        Assert.Equal(97, worse.Mission.BestScore);
        Assert.Equal(3, worse.Mission.Stars);
        Assert.Equal(70, (await service.GetMeAsync(id, default))!.Profile.Experience);
    }

    [Fact]
    public async Task FailedAndCompileErrorRuns_GiveNothing_AndCompileErrorsAreNotAttempts()
    {
        if (CreateStore() is not { } store) return;
        var (service, id, _) = await NewPlayer(store);

        var failed = (await service.RecordRunAsync(id, L("level-01"), Run(false, 0), default))!;
        Assert.Equal(0, failed.XpGained);
        Assert.False(failed.Mission.Completed);
        Assert.Equal(1, failed.Mission.Attempts);
        Assert.Null(failed.UnlockedMissionId);

        var compile = (await service.RecordRunAsync(id, L("level-01"), Run(false, 0, "compile_error"), default))!;
        Assert.Equal(1, compile.Mission.Attempts);
    }

    [Fact]
    public async Task Missions_UnlockSequentially()
    {
        if (CreateStore() is not { } store) return;
        var (service, id, _) = await NewPlayer(store);

        Assert.True(await service.IsMissionUnlockedAsync(id, "level-01", default));
        Assert.False(await service.IsMissionUnlockedAsync(id, "level-03", default));
        Assert.False(await service.IsMissionUnlockedAsync(id, "no-such-level", default));

        await service.RecordRunAsync(id, L("level-01"), Run(true, 90), default);
        Assert.True(await service.IsMissionUnlockedAsync(id, "level-03", default));
        Assert.False(await service.IsMissionUnlockedAsync(id, "level-04", default));
    }

    [Fact]
    public async Task LevelUp_GivesTechPoints_ThatBuyTechnologies()
    {
        if (CreateStore() is not { } store) return;
        var (service, id, _) = await NewPlayer(store);

        var first = (await service.RecordRunAsync(id, L("level-01"), Run(true, 100), default))!;
        Assert.False(first.LevelUp);
        var second = (await service.RecordRunAsync(id, L("level-03"), Run(true, 100), default))!;
        Assert.True(second.LevelUp);                           // 70 + 70 = 140 ≥ 100
        Assert.Equal(2, second.Profile.Level);
        Assert.Equal(1, second.Profile.TechPointsAvailable);

        Assert.Equal(TechUnlockError.PrerequisiteMissing, (await service.UnlockTechnologyAsync(id, "agro-potato", default))!.Error);
        Assert.Equal(TechUnlockError.Unknown, (await service.UnlockTechnologyAsync(id, "nope", default))!.Error);

        var bought = (await service.UnlockTechnologyAsync(id, "agro-carrot", default))!;
        Assert.Equal(TechUnlockError.None, bought.Error);
        Assert.Equal(0, bought.Profile!.TechPointsAvailable);
        Assert.Contains("agro-carrot", bought.Technologies);

        Assert.Equal(TechUnlockError.AlreadyUnlocked, (await service.UnlockTechnologyAsync(id, "agro-carrot", default))!.Error);
        Assert.Equal(TechUnlockError.NotEnoughPoints, (await service.UnlockTechnologyAsync(id, "rob-scanner", default))!.Error);
        Assert.Equal(new[] { "agro-carrot" }, (await service.GetMeAsync(id, default))!.Technologies.ToArray());
    }

    [Fact]
    public async Task Uprooting_UnlocksTheOopsAchievement()
    {
        if (CreateStore() is not { } store) return;
        var (service, id, _) = await NewPlayer(store);
        var u = (await service.RecordRunAsync(id, L("level-07"), Run(false, 0, uproot: true), default))!;
        Assert.Contains(u.NewAchievements, a => a.Id == "oops");
    }

    [Fact]
    public async Task UniversalAchievement_NeedsAllHiddenVariants()
    {
        if (CreateStore() is not { } store) return;
        var (service, id, _) = await NewPlayer(store);
        var u = (await service.RecordRunAsync(id, L("level-12"), Run(true, 100, hidden: 3), default))!;
        Assert.Contains(u.NewAchievements, a => a.Id == "universal");
    }

    [Fact]
    public async Task Players_AreIsolatedFromEachOther()
    {
        if (CreateStore() is not { } store) return;
        var (service, a, _) = await NewPlayer(store);
        var (_, b, _) = await NewPlayer(store);

        await service.RecordRunAsync(a, L("level-01"), Run(true, 100), default);
        Assert.Equal(0, (await service.GetMeAsync(b, default))!.Progress.Count);
        Assert.False(await service.IsMissionUnlockedAsync(b, "level-03", default));
    }

    [Fact]
    public async Task UnknownPlayer_IsHandledGracefully()
    {
        if (CreateStore() is not { } store) return;
        var service = new PlayerService(store);
        var ghost = Guid.NewGuid();

        Assert.Null(await service.GetMeAsync(ghost, default));
        Assert.Null(await service.RecordRunAsync(ghost, L("level-01"), Run(true, 100), default));
        Assert.Null(await service.UnlockTechnologyAsync(ghost, "agro-carrot", default));
        Assert.False(await service.IsMissionUnlockedAsync(ghost, "level-03", default));
    }

    [Fact]
    public async Task ParallelRuns_NeverAwardTheFirstCompletionTwice()
    {
        if (CreateStore() is not { } store) return;
        var (service, id, _) = await NewPlayer(store);

        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ =>
            Task.Run(() => service.RecordRunAsync(id, L("level-01"), Run(true, 100), default))));

        Assert.Equal(70, results.Sum(r => r!.XpGained));
        Assert.Equal(1, results.Count(r => r!.XpGained > 0));
        var me = (await service.GetMeAsync(id, default))!;
        Assert.Equal(70, me.Profile.Experience);
        Assert.Equal(8, me.Progress.Single().Attempts);
        Assert.Equal(2, me.Achievements.Count);
    }

    [Fact]
    public async Task State_SurvivesCreatingANewStoreInstance()
    {
        if (!PersistsAcrossInstances || CreateStore() is not { } first) return;
        var (service, id, token) = await NewPlayer(first);
        await service.RecordRunAsync(id, L("level-01"), Run(true, 100), default);

        var second = new PlayerService(CreateStore()!);
        Assert.Equal((true, (Guid?)id), await second.AuthenticateAsync("Bearer " + token, default));
        Assert.Equal(70, (await second.GetMeAsync(id, default))!.Profile.Experience);
    }

    // ---- библиотека программ ----
    [Fact]
    public async Task Programs_SaveOverwriteListDelete()
    {
        if (CreateStore() is not { } store) return;
        var (service, id, _) = await NewPlayer(store);

        var a = await service.SaveProgramAsync(id, "  Урожай  ", "Drone.Harvest();", default);
        Assert.Equal("Урожай", a.Name);
        var again = await service.SaveProgramAsync(id, "Урожай", "Drone.MoveForward();", default);
        Assert.Equal(a.Id, again.Id);

        var list = await service.ListProgramsAsync(id, default);
        Assert.Equal("Drone.MoveForward();", Assert.Single(list).Source);

        await service.SaveProgramAsync(id, "Второй", "// ok", default);
        Assert.Equal(2, (await service.ListProgramsAsync(id, default)).Count);

        Assert.True(await service.DeleteProgramAsync(id, a.Id, default));
        Assert.False(await service.DeleteProgramAsync(id, a.Id, default));
        Assert.Equal("Второй", Assert.Single(await service.ListProgramsAsync(id, default)).Name);
    }

    [Fact]
    public async Task Programs_OfOtherPlayers_AreInvisibleAndUndeletable()
    {
        if (CreateStore() is not { } store) return;
        var (service, owner, _) = await NewPlayer(store);
        var (_, stranger, _) = await NewPlayer(store);

        var saved = await service.SaveProgramAsync(owner, "секрет", "// мой код", default);
        Assert.Empty(await service.ListProgramsAsync(stranger, default));
        Assert.False(await service.DeleteProgramAsync(stranger, saved.Id, default));
        Assert.Single(await service.ListProgramsAsync(owner, default));
    }

    [Fact]
    public async Task Programs_AreValidated_AndLimited()
    {
        if (CreateStore() is not { } store) return;
        var (service, id, _) = await NewPlayer(store);

        await Assert.ThrowsAsync<ProgramValidationException>(() => service.SaveProgramAsync(id, "  ", "x", default));
        await Assert.ThrowsAsync<ProgramValidationException>(() => service.SaveProgramAsync(id, new string('я', 101), "x", default));
        await Assert.ThrowsAsync<ProgramValidationException>(() => service.SaveProgramAsync(id, "ok", null, default));
        await Assert.ThrowsAsync<ProgramValidationException>(() =>
            service.SaveProgramAsync(id, "ok", new string('x', CompilerService.MaxCodeLength + 1), default));

        for (var i = 0; i < PlayerService.MaxPrograms; i++)
            await service.SaveProgramAsync(id, $"p{i}", "// x", default);
        await Assert.ThrowsAsync<ProgramValidationException>(() => service.SaveProgramAsync(id, "лишняя", "// x", default));
        await service.SaveProgramAsync(id, "p0", "// обновление существующей", default);   // перезапись разрешена
        Assert.Equal(PlayerService.MaxPrograms, (await service.ListProgramsAsync(id, default)).Count);
    }
}

public class InMemoryPlayerStoreTests : PlayerStoreContract
{
    protected override IPlayerStore? CreateStore() => new InMemoryPlayerStore();
}

public class PostgresPlayerStoreTests : PlayerStoreContract
{
    private static readonly Lazy<string?> ConnectionString = new(() =>
    {
        var cs = Environment.GetEnvironmentVariable("GREENBYTE_TEST_DB");
        if (string.IsNullOrWhiteSpace(cs)) return null;
        new MigrationRunner(() => new NpgsqlConnection(cs), NullLogger<MigrationRunner>.Instance)
            .MigrateAsync().GetAwaiter().GetResult();
        return cs;
    });

    protected override bool PersistsAcrossInstances => true;

    protected override IPlayerStore? CreateStore() =>
        ConnectionString.Value is { } cs ? new PostgresPlayerStore(() => new NpgsqlConnection(cs)) : null;

    [Fact]
    public void PostgresIsConfiguredInCi()
    {
        // защита от «зелёных, но пустых» тестов: в CI база обязана быть настроена
        if (Environment.GetEnvironmentVariable("CI") == "true")
            Assert.True(ConnectionString.Value is not null, "GREENBYTE_TEST_DB is not set in CI");
    }

    [Fact]
    public async Task Migrations_AreAppliedOnce_AndRerunningDoesNothing()
    {
        if (ConnectionString.Value is not { } cs) return;
        var runner = new MigrationRunner(() => new NpgsqlConnection(cs), NullLogger<MigrationRunner>.Instance);

        Assert.Equal(0, await runner.MigrateAsync());
        await using var conn = new NpgsqlConnection(cs);
        await conn.OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT count(*) FROM schema_migrations";
        Assert.Equal((long)MigrationRunner.LoadMigrations().Count, Convert.ToInt64(await cmd.ExecuteScalarAsync()));
    }

    [Fact]
    public async Task CatalogsInTheDatabase_MatchTheCode()
    {
        if (ConnectionString.Value is not { } cs) return;
        await using var conn = new NpgsqlConnection(cs);
        await conn.OpenAsync();

        async Task<List<string>> Ids(string sql)
        {
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = sql;
            await using var r = await cmd.ExecuteReaderAsync();
            var list = new List<string>();
            while (await r.ReadAsync()) list.Add(r.GetString(0));
            return list;
        }

        Assert.Equal(Levels.List.Select(l => l.Id).ToArray(), (await Ids("SELECT id FROM missions ORDER BY sort_order")).ToArray());
        Assert.Equal(Achievements.All.Select(a => a.Id).OrderBy(x => x, StringComparer.Ordinal).ToArray(),
            (await Ids("SELECT id FROM achievements")).OrderBy(x => x, StringComparer.Ordinal).ToArray());
        Assert.Equal(TechTree.All.Select(t => t.Id).OrderBy(x => x, StringComparer.Ordinal).ToArray(),
            (await Ids("SELECT id FROM technologies")).OrderBy(x => x, StringComparer.Ordinal).ToArray());
    }
}
