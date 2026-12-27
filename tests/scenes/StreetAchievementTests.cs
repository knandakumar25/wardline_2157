using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>The 3D missions report damage, dodges, parries and boss defeats to the achievements.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class StreetAchievementTests
{
    private const string Scratch = "user://street_achievement_test.json";
    private LaterStreet _mission;

    /// <summary>Removes the mission and points the autoload back at a file it never writes.</summary>
    [GdUnit4.AfterTest]
    public void Unload()
    {
        _mission?.GetTree().SetDeferred(SceneTree.PropertyName.Paused, false);
        _mission?.Free();
        _mission = null;
        GameAchievements.Instance.UseFileForTests("user://never_written_by_tests.json");
        Set(GameAchievements.Instance, "_persist", false);
        DirAccess.RemoveAbsolute(Scratch);
        Cleanup();
    }

    /// <summary>A hit, a Mirage roll, a parried bolt and the Mission 7 boss are all counted.</summary>
    [GdUnit4.TestCase]
    public async Task MissionPlayIsReported()
    {
        GameAchievements game = GameAchievements.Instance;
        game.UseFileForTests(Scratch);
        _mission = GD.Load<PackedScene>(LevelCatalog.ScenePath(7)).Instantiate<LaterStreet>();
        Root.AddChild(_mission);
        await Frames(2);
        Assert.That(game.DamageTaken, Is.False);
        _mission.Hero.TakeDamage(5);
        Assert.That(game.DamageTaken, Is.True);

        int dashes = game.Rules.MirageDashes;
        _mission.Hero.Become("Mirage Blade");
        _mission.Hero.Dodge(Vector3.Zero);
        Assert.That(game.Rules.MirageDashes, Is.EqualTo(dashes + 1));

        _mission.Hero.Become("Cyber Shogun");
        _mission.Hero.Restore(new Vector3(2, 0, 0));
        int parries = game.Rules.ParriesLandedCount;
        _mission.Hero.Parry();
        var bolt = new EnergyBolt { Hero = _mission.Hero, Position = _mission.Hero.Position, Direction = Vector3.Left };
        _mission.AddChild(bolt);
        // Stepped by hand: a bolt flies on physics frames, which a test cannot count on.
        bolt._PhysicsProcess(0.001);
        Assert.That(game.Rules.ParriesLandedCount, Is.EqualTo(parries + 1));

        _mission.StartAtBoss();
        _mission.Collect();
        _mission.Collect();
        for (int phase = 0; phase < 2; phase++)
        {
            _mission.Boss.TakeReflected(10000);
            foreach (SentryRobot sentry in _mission.Defenders(_mission.Spec.Waves[phase]).ToArray())
                sentry.TakeHit(10000);
            _mission.Boss.Tick(0.01f);
            _mission.Collect();
        }
        _mission.Boss.TakeReflected(10000);
        _mission.Boss.Tick(0.01f);
        Assert.That(game.Rules.BossesDown, Does.Contain("IgnisColossusBoss2D"));
    }

    /// <summary>Every later boss maps to a name the rules accept.</summary>
    [GdUnit4.TestCase]
    public void LaterBossesHaveKnownNames()
    {
        foreach (string prefix in new[] { "boss_phase", "aero_guardian_phase", "spire_sentinel_phase",
                     "nexus_overseer_phase", "bastion_praetor_phase", "void_commander_phase" })
            Assert.That(AchievementRules.Bosses, Does.Contain(LaterStreet.AchievementName(prefix)));
    }
}
