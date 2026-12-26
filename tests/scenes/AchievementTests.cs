using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>Achievement rules, the autoload's file and backend queue, and the Epic settings file.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class AchievementTests
{
    private const string Unused = "user://never_written_by_tests.json";

    /// <summary>A backend that records what it is sent.</summary>
    private sealed class FakeBackend : IAchievementBackend
    {
        public bool Accept = true;
        public readonly List<string> Unlocked = new();
        public readonly List<(string, int)> Ingested = new();

        public Task<bool> ConnectAsync() => Task.FromResult(Accept);

        public Task<bool> UnlockAsync(string id)
        {
            if (Accept) Unlocked.Add(id);
            return Task.FromResult(Accept);
        }

        public Task<bool> IngestAsync(string name, int amount)
        {
            if (Accept) Ingested.Add((name, amount));
            return Task.FromResult(Accept);
        }
    }

    /// <summary>Points the autoload back at a file it never writes.</summary>
    [GdUnit4.AfterTest]
    public void After()
    {
        GameAchievements.Instance.UseFileForTests(Unused);
        Set(GameAchievements.Instance, "_persist", false);
        Cleanup();
    }

    private static IReadOnlyList<string> Clear(AchievementRules rules, int mission, bool flawless = false, int operatives = 1, int cities = 0, int far = 0) =>
        rules.MissionCleared(mission, flawless, operatives, cities, far);

    /// <summary>The first defeat unlocks once.</summary>
    [GdUnit4.TestCase]
    public void FirstBloodUnlocksOnce()
    {
        var rules = new AchievementRules();
        Assert.That(rules.EnemyDefeated(), Is.EqualTo(new[] { "first_blood" }));
        Assert.That(rules.EnemyDefeated(), Is.Empty);
    }

    /// <summary>Acts unlock at their missions, and a replay does not lower the count.</summary>
    [GdUnit4.TestCase]
    public void ActMarkersAndReplay()
    {
        var rules = new AchievementRules();
        Assert.That(Clear(rules, 3), Is.EqualTo(new[] { "open_world" }));
        Assert.That(Clear(rules, 4), Is.EqualTo(new[] { "act_1_clear" }));
        Assert.That(Clear(rules, 8), Is.EqualTo(new[] { "act_2_clear" }));
        Assert.That(Clear(rules, 12), Is.EqualTo(new[] { "act_3_clear" }));
        Clear(rules, 2);
        Assert.That(rules.Stats()["missions_cleared"], Is.EqualTo(12));
    }

    /// <summary>A mission without damage is flawless.</summary>
    [GdUnit4.TestCase]
    public void FlawlessMission()
    {
        var rules = new AchievementRules();
        Assert.That(Clear(rules, 1), Is.EqualTo(new[] { "open_world" }));
        Assert.That(Clear(rules, 2, true), Is.EqualTo(new[] { "flawless_mission" }));
    }

    /// <summary>The first boss and the full set of bosses unlock.</summary>
    [GdUnit4.TestCase]
    public void Bosses()
    {
        var rules = new AchievementRules();
        Assert.That(rules.BossDefeated("CyberBossMech2D"), Is.EqualTo(new[] { "vanguard_x_down" }));
        Assert.That(rules.BossDefeated("CyberBossMech2D"), Is.Empty);
        Assert.That(rules.BossDefeated("NotABoss"), Is.Empty);
        foreach (string boss in new[] { "AeroCenturionBoss2D", "BastionPraetorBoss2D", "IgnisColossusBoss2D", "NexusOverseerBoss2D", "SpireSentinelBoss2D" })
            Assert.That(rules.BossDefeated(boss), Is.Empty);
        Assert.That(rules.BossDefeated("VoidCommanderBoss2D"), Is.EqualTo(new[] { "all_bosses" }));
        Assert.That(rules.Stats()["bosses_defeated"], Is.EqualTo(7));
    }

    /// <summary>Parries and dashes unlock at their targets.</summary>
    [GdUnit4.TestCase]
    public void CountersUnlockAtTargets()
    {
        var rules = new AchievementRules();
        for (int i = 0; i < 49; i++) Assert.That(rules.ParryLanded(), Is.Empty);
        Assert.That(rules.ParryLanded(), Is.EqualTo(new[] { "parry_master" }));
        Assert.That(rules.ParryLanded(), Is.Empty);
        for (int i = 0; i < 99; i++) Assert.That(rules.MirageDashed(), Is.Empty);
        Assert.That(rules.MirageDashed(), Is.EqualTo(new[] { "mirage_blade_dash" }));
        Assert.That(rules.Stats()["parries_landed"], Is.EqualTo(51));
    }

    /// <summary>A full squad and open cities unlock.</summary>
    [GdUnit4.TestCase]
    public void SquadAndCities()
    {
        var rules = new AchievementRules();
        Assert.That(Clear(rules, 5, false, 6, 1), Is.EquivalentTo(new[] { "open_world", "act_1_clear", "squad_complete", "skyport_open" }));
        Assert.That(Clear(rules, 12, false, 6, 10, 4), Is.EquivalentTo(new[] { "act_2_clear", "act_3_clear", "far_cities" }));
        Assert.That((rules.Stats()["operatives_unlocked"], rules.Stats()["cities_unlocked"]), Is.EqualTo((6, 10)));
    }

    /// <summary>State round-trips, and damaged data gives safe values.</summary>
    [GdUnit4.TestCase]
    public void RoundTripAndDamagedData()
    {
        var rules = new AchievementRules();
        rules.EnemyDefeated();
        rules.BossDefeated("CyberBossMech2D");
        rules.ParryLanded();
        rules.AddPlaytime(61.5);
        var copy = AchievementRules.FromDictionary(Json.ParseString(Json.Stringify(rules.ToDictionary())));
        Assert.That(copy.Unlocked, Is.EquivalentTo(new[] { "first_blood", "vanguard_x_down" }));
        Assert.That((copy.ParriesLandedCount, copy.Stats()["total_playtime_seconds"]), Is.EqualTo((1, 61)));
        var bad = AchievementRules.FromDictionary(Json.ParseString("{\"unlocked\":\"nope\",\"missions_cleared\":999,\"parries_landed\":-5,\"bosses\":[1,\"x\"]}"));
        Assert.That(bad.Unlocked, Is.Empty);
        Assert.That((bad.MissionsCleared, bad.ParriesLandedCount), Is.EqualTo((12, 0)));
        Assert.That(AchievementRules.FromDictionary(default).Unlocked, Is.Empty);
    }

    /// <summary>The autoload's file round-trips, and damage tracking restarts with each run.</summary>
    [GdUnit4.TestCase]
    public void AutoloadFileAndRunState()
    {
        const string path = "user://test_achievements.json";
        var game = GameAchievements.Instance;
        game.UseFileForTests(path);
        game.EnemyDefeated();
        game.SaveFile();
        game.UseFileForTests(path);
        game.LoadFile();
        Assert.That(game.Rules.Unlocked, Does.Contain("first_blood"));
        game.PlayerDamaged();
        Assert.That(game.DamageTaken, Is.True);
        game.RunStarted();
        Assert.That(game.DamageTaken, Is.False);
        DirAccess.RemoveAbsolute(path);
    }

    /// <summary>The backend gets unlocks and stat increases, and nothing twice after a reload.</summary>
    [GdUnit4.TestCase]
    public async Task BackendGetsUnlocksAndStatIncreases()
    {
        const string path = "user://test_achievements_backend.json";
        var game = GameAchievements.Instance;
        game.UseFileForTests(path);
        var backend = new FakeBackend();
        game.EnemyDefeated();
        await game.StartBackend(backend);
        Assert.That(backend.Unlocked, Is.EqualTo(new[] { "first_blood" }));
        for (int i = 0; i < 3; i++) game.ParryLanded();
        await (Task)Call(game, "Flush");
        game.ParryLanded();
        await (Task)Call(game, "Flush");
        Assert.That(backend.Ingested.Where(entry => entry.Item1 == "parries_landed"), Is.EqualTo(new[] { ("parries_landed", 3), ("parries_landed", 1) }));
        game.SaveFile();
        game.UseFileForTests(path);
        game.LoadFile();
        var again = new FakeBackend();
        await game.StartBackend(again);
        Assert.That(again.Ingested, Is.Empty);
        DirAccess.RemoveAbsolute(path);
    }

    /// <summary>What the backend refuses is sent again later.</summary>
    [GdUnit4.TestCase]
    public async Task RefusedSendsAreRetried()
    {
        const string path = "user://test_achievements_retry.json";
        var game = GameAchievements.Instance;
        game.UseFileForTests(path);
        var backend = new FakeBackend();
        await game.StartBackend(backend);
        backend.Accept = false;
        game.EnemyDefeated();
        game.ParryLanded();
        await (Task)Call(game, "Flush");
        Assert.That(backend.Unlocked, Is.Empty);
        backend.Accept = true;
        await (Task)Call(game, "Flush");
        Assert.That(backend.Unlocked, Is.EqualTo(new[] { "first_blood" }));
        Assert.That(backend.Ingested, Does.Contain(("parries_landed", 1)));
        DirAccess.RemoveAbsolute(path);
    }

    /// <summary>Every Epic setting must be present. The file here is made up for the test.</summary>
    [GdUnit4.TestCase]
    public void ConfigNeedsEveryValue()
    {
        const string path = "user://test_eos_config.cfg";
        var file = new ConfigFile();
        foreach (string key in Get<string[]>(typeof(EosBackend), "RequiredKeys"))
            file.SetValue("eos", key, "x");
        file.Save(path);
        var paths = new[] { path };
        Assert.That(EosBackend.ReadConfig(paths).Count, Is.EqualTo(5));
        file.SetValue("eos", "client_secret", "");
        file.Save(path);
        Assert.That(EosBackend.ReadConfig(paths), Is.Null);
        DirAccess.RemoveAbsolute(path);
        Assert.That(EosBackend.ReadConfig(paths), Is.Null);
    }
}
