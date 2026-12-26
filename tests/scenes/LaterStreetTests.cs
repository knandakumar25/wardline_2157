using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>
/// The 3D Missions 7 to 12: each is driven from its first objective to its result, with the hero moved by hand
/// and sentries, barriers and the boss triggered directly. This checks the rules connect, not that the streets
/// can be walked or the fights won.
/// </summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class LaterStreetTests
{
    private const float Pixel = 1 / 80f;
    private LaterStreet _mission;

    /// <summary>Removes the mission.</summary>
    [GdUnit4.AfterTest]
    public void Unload()
    {
        _mission.GetTree().Paused = false;
        _mission.Free();
    }

    /// <summary>Every objective of a mission, in order.</summary>
    [GdUnit4.TestCase(7)]
    [GdUnit4.TestCase(8)]
    [GdUnit4.TestCase(9)]
    [GdUnit4.TestCase(10)]
    [GdUnit4.TestCase(11)]
    [GdUnit4.TestCase(12)]
    public async Task ObjectivesRunToCompletion(int number)
    {
        Assert.That(LevelCatalog.ScenePath(number), Is.EqualTo($"res://scenes/prototype3d/mission{number}.tscn"));
        _mission = GD.Load<PackedScene>(LevelCatalog.ScenePath(number)).Instantiate<LaterStreet>();
        Root.AddChild(_mission);
        await Frames(2);
        LaterSpec spec = _mission.Spec;
        for (int step = 0; step < 80 && !_mission.MissionComplete; step++)
        {
            var group = spec.Groups.FirstOrDefault(g => spec.Rules.CanStartFormation(g.Id));
            if (group.Id != null)
            {
                await Go((spec.Waves.Contains(group.Id) ? 21800 : (group.First + group.Second) / 2) * Pixel);
                _mission.Collect();
                Assert.That(_mission.Defenders(group.Id), Is.Not.Empty, group.Id);
                foreach (SentryRobot sentry in _mission.Defenders(group.Id).ToArray())
                    sentry.TakeHit(10000);
                _mission.Collect();
                continue;
            }
            string current = spec.Rules.Objectives.First(id => !spec.Rules.Has(id));
            var gate = spec.Gates.FirstOrDefault(g => g.Event == current);
            if (gate.Name != null)
                _mission.Gate(gate.Name).Affect();
            else if (current == spec.Laser.Event)
            {
                _mission.Hero.Become("Mirage Blade");
                _mission.Hero.Restore(new Vector3(spec.Laser.X * Pixel - 1, 0, 0));
                _mission.Hero.UseAbility();
            }
            else if (current == spec.Heat.Event)
                Cross(spec.Heat.X * Pixel);
            else if (current.StartsWith(spec.BossPrefix))
            {
                await Go(21800 * Pixel);
                Assert.That(_mission.Boss, Is.Not.Null, current);
                _mission.Boss.TakeReflected(10000);
                _mission.Boss.Tick(0.01f);
            }
            else if (current != "extract")
                foreach (float terminal in spec.Terminals)
                    await Go(terminal * Pixel);
            else
            {
                foreach (float terminal in spec.Terminals)
                    await Go(terminal * Pixel);
                await Go(spec.Exit * Pixel);
            }
            _mission.Collect();
        }
        Assert.That(_mission.MissionComplete, Is.True, "stuck at " + spec.Rules.Objectives.FirstOrDefault(id => !spec.Rules.Has(id)));
        await Frames(2);
        Assert.That(_mission.GetChildren().Any(c => c.Name.ToString().EndsWith("Aftermath")), Is.True, "the ending cutscene");
    }

    /// <summary>The last blow kills him even with that phase's sentries still standing.</summary>
    [GdUnit4.TestCase]
    public async Task NoHealthMeansDead()
    {
        _mission = GD.Load<PackedScene>(LevelCatalog.ScenePath(7)).Instantiate<LaterStreet>();
        Root.AddChild(_mission);
        await Frames(2);
        _mission.StartAtBoss();
        _mission.Collect();
        _mission.Collect();
        for (int phase = 0; phase < 2; phase++)
        {
            _mission.Boss.TakeReflected(10000);
            Assert.That(_mission.Boss.Waiting, Is.True);
            foreach (SentryRobot sentry in _mission.Defenders(_mission.Spec.Waves[phase]).ToArray())
                sentry.TakeHit(10000);
            _mission.Boss.Tick(0.01f);
            _mission.Collect();
        }
        Assert.That(_mission.Defenders(_mission.Spec.Waves[2]), Is.Not.Empty);
        _mission.Boss.TakeReflected(10000);
        _mission.Boss.Tick(0.01f);
        Assert.That(_mission.Boss.Alive, Is.False);
    }

    /// <summary>A defeat in phase 2 brings the boss back in phase 2.</summary>
    [GdUnit4.TestCase]
    public async Task ABeatenPhaseStaysBeaten()
    {
        _mission = GD.Load<PackedScene>(LevelCatalog.ScenePath(7)).Instantiate<LaterStreet>();
        Root.AddChild(_mission);
        await Frames(2);
        _mission.StartAtBoss();
        _mission.Collect();
        _mission.Collect();
        foreach (SentryRobot sentry in _mission.Defenders(_mission.Spec.Waves[0]).ToArray())
            sentry.TakeHit(10000);
        _mission.Boss.TakeReflected(10000);
        _mission.Boss.Tick(0.01f);
        Assert.That(_mission.Boss.Phase, Is.EqualTo(2));
        _mission.Hero.TakeDamage(10000);
        Assert.That(_mission.Boss, Is.Null);
        _mission.Hero.Restore(_mission.Checkpoint);
        _mission.Collect();
        Assert.That(_mission.Boss.Phase, Is.EqualTo(2));
        Assert.That(_mission.Boss.Health, Is.EqualTo(_mission.Spec.Boss.Health * _mission.Spec.Boss.FirstFloor));
    }

    /// <summary>The play-testing shortcut brings the boss on.</summary>
    [GdUnit4.TestCase(7)]
    [GdUnit4.TestCase(12)]
    public async Task ShortcutReachesTheBoss(int number)
    {
        _mission = GD.Load<PackedScene>(LevelCatalog.ScenePath(number)).Instantiate<LaterStreet>();
        Root.AddChild(_mission);
        await Frames(2);
        Assert.That(_mission.StartAtBoss(), Is.True);
        _mission.Collect();
        Assert.That(_mission.Boss, Is.Not.Null);
    }

    /// <summary>Raises the Bulwark and carries the hero over the heat vent.</summary>
    private void Cross(float x)
    {
        _mission.Hero.Become("Surya Prime");
        _mission.Hero.Restore(new Vector3(x - 4, 0, 0));
        _mission.CheckCrossing();
        _mission.Hero.UseAbility();
        foreach (float offset in new[] { -2f, 0, 2, 3 })
        {
            _mission.Hero.Position = new Vector3(x + offset, 0, 0);
            _mission.CheckCrossing();
        }
    }

    /// <summary>Moves the hero with sentries and the boss held still and lets the mission react.</summary>
    private async Task Go(float x)
    {
        _mission.Hero.Restore(new Vector3(x, 0, 0));
        _mission.Collect();
        await Frames(2);
        foreach (Node node in _mission.GetChildren())
            if (node is SentryRobot or GuardianBoss)
                node.ProcessMode = Node.ProcessModeEnum.Disabled;
        _mission.Collect();
    }

    /// <summary>Waits for a number of physics frames.</summary>
    private static async Task Frames(int count)
    {
        var tree = (SceneTree)Engine.GetMainLoop();
        for (int i = 0; i < count; i++)
            await Root.ToSignal(tree, SceneTree.SignalName.PhysicsFrame);
    }
}
