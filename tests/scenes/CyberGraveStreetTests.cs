using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>
/// The 3D Mission 6: pods waiting their turn and the whole route, including the laser blink and the heat vent
/// crossing. The hero is moved by hand and sentries, barriers and pods are triggered directly, so this is not
/// a play-through; the timing of the Bulwark crossing on foot is not tried.
/// </summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class CyberGraveStreetTests
{
    private const float Pixel = 1 / 80f;
    private CyberGraveStreet _mission;

    /// <summary>Loads a fresh mission.</summary>
    [GdUnit4.BeforeTest]
    public async Task Load()
    {
        _mission = GD.Load<PackedScene>("res://scenes/prototype3d/mission6.tscn").Instantiate<CyberGraveStreet>();
        Root.AddChild(_mission);
        await Frames(2);
    }

    /// <summary>Removes the mission.</summary>
    [GdUnit4.AfterTest]
    public void Unload()
    {
        _mission.GetTree().Paused = false;
        _mission.Free();
    }

    /// <summary>The campaign's Mission 6 opens the 3D scene.</summary>
    [GdUnit4.TestCase]
    public void CampaignOpensTheThreeDimensionalMission() =>
        Assert.That(LevelCatalog.ScenePath(6), Is.EqualTo("res://scenes/prototype3d/mission6.tscn"));

    /// <summary>A pod ignores strikes before the sump is clear.</summary>
    [GdUnit4.TestCase]
    public void PodsWaitForTheirTurn()
    {
        _mission.Pod("pod:1").TakeHit(100);
        Assert.That(_mission.Pod("pod:1").Alive, Is.True);
    }

    /// <summary>Every objective in order, to the result.</summary>
    [GdUnit4.TestCase]
    public async Task ObjectivesRunToCompletion()
    {
        await Beat("sump1", 1750);
        await Beat("sump2", 3150);
        await Beat("incubate1", 4950);
        _mission.Pod("pod:1").TakeHit(10);
        await Beat("incubate2", 6350);
        _mission.Pod("pod:2").TakeHit(10);
        await Beat("incubate3", 7550);
        Assert.That(_mission.Progress.Has("incubation_cleared"), Is.True);
        _mission.Gate("CoolantVentGate").Affect();
        await Beat("coolant1", 9950);
        await Beat("coolant2", 11350);
        Assert.That(_mission.Progress.Has("coolant_override"), Is.True);
        _mission.Gate("ResonanceLock").Affect();
        await Beat("resonance1", 14350);
        await Beat("resonance2", 15450);
        Assert.That(_mission.Progress.Has("resonance_bypass"), Is.True);
        _mission.Hero.Become("Mirage Blade");
        _mission.Hero.Restore(new Vector3(15800 * Pixel - 1, 0, 0));
        _mission.Hero.UseAbility();
        await Beat("laser1", 16850);
        Assert.That(_mission.Progress.Has("grid_phase"), Is.True);

        _mission.Hero.Become("Surya Prime");
        float vent = 17500 * Pixel;
        _mission.Hero.Restore(new Vector3(vent - 4, 0, 0));
        _mission.CheckCrossing();
        _mission.Hero.UseAbility();
        foreach (float offset in new[] { -2f, 0, 2, 3 })
        {
            _mission.Hero.Position = new Vector3(vent + offset, 0, 0);
            _mission.CheckCrossing();
        }
        await Beat("siphon1", 18950);
        await Beat("siphon2", 20350);
        Assert.That(_mission.Progress.Has("siphon_contain"), Is.True);
        await Beat("core1", 23350);
        await Beat("core2", 24150);
        await Beat("core3", 24950);
        await Go(24600 * Pixel);
        Assert.That(_mission.Progress.Has("vault_override"), Is.True);
        await Go(25400 * Pixel);
        Assert.That(_mission.MissionComplete, Is.True);
        await Frames(2);
        Assert.That(_mission.GetNodeOrNull("CyberGraveAftermath"), Is.Not.Null, "the ending cutscene");
    }

    /// <summary>Walks up to a group and fells it.</summary>
    private async Task Beat(string group, float x)
    {
        await Go(x * Pixel);
        Assert.That(_mission.Defenders(group), Is.Not.Empty, group);
        foreach (SentryRobot sentry in _mission.Defenders(group).ToArray())
            sentry.TakeHit(10000);
        _mission.Collect();
    }

    /// <summary>Moves the hero with sentries held still and lets the mission react.</summary>
    private async Task Go(float x)
    {
        _mission.Hero.Restore(new Vector3(x, 0, 0));
        _mission.Collect();
        await Frames(2);
        foreach (SentryRobot sentry in _mission.GetChildren().OfType<SentryRobot>())
            sentry.ProcessMode = Node.ProcessModeEnum.Disabled;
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
