using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>
/// The 3D Mission 4: Surya's Bulwark crossings, the Voss fight's phases and pylons, a defeat in the arena, and
/// the whole route to the Act I result. The hero is moved by hand, barriers are opened and sentries and the
/// boss are damaged directly, so this is not a play-through.
/// </summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class AegisStreetTests
{
    private const float Pixel = 1 / 80f;
    private AegisStreet _mission;

    /// <summary>Loads a fresh mission and ends the arrival cinematic.</summary>
    [GdUnit4.BeforeTest]
    public async Task Load()
    {
        _mission = GD.Load<PackedScene>("res://scenes/prototype3d/mission4.tscn").Instantiate<AegisStreet>();
        Root.AddChild(_mission);
        await Frames(2);
        _mission.GetNode("ShatteredAegisIntro").EmitSignal(ShatteredAegisIntro.SignalName.Finished);
        await Frames(2);
    }

    /// <summary>Removes the mission.</summary>
    [GdUnit4.AfterTest]
    public void Unload()
    {
        _mission.GetTree().Paused = false;
        _mission.Free();
    }

    /// <summary>Pad B attacks, so only Start opens the pause menu; B still closes it. The hint follows the pad.</summary>
    [GdUnit4.TestCase]
    public void StartPausesAndTheAttackButtonDoesNot()
    {
        var menu = (PauseMenu)_mission.GetNode("PauseLayer").GetChild(0);
        menu._UnhandledInput(new InputEventJoypadButton { ButtonIndex = JoyButton.B, Pressed = true });
        Assert.That(_mission.GetTree().Paused, Is.False);
        menu._UnhandledInput(new InputEventJoypadButton { ButtonIndex = JoyButton.Start, Pressed = true });
        Assert.That(_mission.GetTree().Paused, Is.True);
        menu._UnhandledInput(new InputEventJoypadButton { ButtonIndex = JoyButton.B, Pressed = true });
        Assert.That(_mission.GetTree().Paused, Is.False);

        InputPromptService.Instance.ObserveInput(new InputEventJoypadButton { ButtonIndex = JoyButton.X, Pressed = true });
        Label hint = _mission.GetNode("Hud").GetChildren().OfType<Label>().Last();
        Assert.That(hint.Text, Does.Contain("L-Stick").And.Not.Contain("WASD"));
        InputPromptService.Instance.ObserveInput(new InputEventKey { Keycode = Key.W, Pressed = true });
        Assert.That(hint.Text, Does.Contain("WASD"));
    }

    /// <summary>Oceanus's bolt reaches a sentry a sword cannot, and hits it once.</summary>
    [GdUnit4.TestCase]
    public void OceanusHitsFromRange()
    {
        var sentry = new SentryRobot { Position = new Vector3(20, 0, 0), Health = 70, Hero = _mission.Hero };
        _mission.AddChild(sentry);
        sentry.ProcessMode = Node.ProcessModeEnum.Disabled;
        _mission.Hero.Become("Oceanus");
        _mission.Hero.Restore(new Vector3(12, 0, 0));
        _mission.Hero.UseAbility();
        WaterBolt bolt = _mission.GetChildren().OfType<WaterBolt>().Single();
        for (int i = 0; i < 60 && !bolt.IsQueuedForDeletion(); i++)
            bolt.Tick(1 / 60f);
        Assert.That(sentry.Health, Is.EqualTo(70 - WaterBolt.Damage));
    }

    /// <summary>A defeat in phase 2 brings Voss back in phase 2, pylons and all.</summary>
    [GdUnit4.TestCase]
    public void ABeatenPhaseStaysBeaten()
    {
        _mission.StartAtBoss();
        _mission.Collect();
        _mission.Boss.TakeReflected(100);
        _mission.Hero.TakeDamage(10000);
        _mission.Hero.Restore(_mission.Checkpoint with { X = 21550 * Pixel });
        _mission.Collect();
        Assert.That(_mission.Boss.Phase, Is.EqualTo(2));
        Assert.That(_mission.Boss.Health, Is.EqualTo(200));
        Assert.That(_mission.Boss.Shielded, Is.True);
    }

    /// <summary>The play-testing shortcut brings Voss on.</summary>
    [GdUnit4.TestCase]
    public void ShortcutReachesVoss()
    {
        Assert.That(_mission.StartAtBoss(), Is.True);
        _mission.Collect();
        Assert.That(_mission.Boss, Is.Not.Null);
    }

    /// <summary>The campaign's Mission 4 opens the 3D scene.</summary>
    [GdUnit4.TestCase]
    public void CampaignOpensTheThreeDimensionalMission() =>
        Assert.That(LevelCatalog.ScenePath(4), Is.EqualTo("res://scenes/prototype3d/mission4.tscn"));

    /// <summary>A control ignores strikes until its defenders are beaten.</summary>
    [GdUnit4.TestCase]
    public void ControlsWaitForTheirTurn()
    {
        ShieldBeacon control = _mission.Control("ApproachControl");
        control.TakeHit(100);
        Assert.That(control.Alive, Is.True);
    }

    /// <summary>The whole route, including both crossings and the three phases of the boss.</summary>
    [GdUnit4.TestCase]
    public async Task ObjectivesRunToCompletion()
    {
        await Beat("s1-3", 3250);
        _mission.Control("ApproachControl").TakeHit(100);
        await Beat("s2-1", 4700);
        await Beat("s2-2", 5800);
        await Go(6400 * Pixel);
        Assert.That(_mission.Recruited("Surya Prime"), Is.True);
        Cross(6900);
        Assert.That(_mission.Progress.Has("lesson:bulwark"), Is.True);
        Cross(7450);
        Assert.That(_mission.Progress.Has("crossing:bulwark"), Is.True);
        await Beat("s3-3", 10850);
        _mission.Gate("CoolantIntake").Affect();
        await Beat("s4-3", 15200);
        _mission.Gate("GunCoolant").Affect();
        await Go(16500 * Pixel);
        Assert.That(_mission.Gate("MaintenanceBreach").Cleared, Is.True, "either route opens both");

        _mission.Hero.Become("Mirage Blade");
        _mission.Hero.Restore(new Vector3(17400 * Pixel - 1, 0, 0));
        _mission.Hero.UseAbility();
        Assert.That(_mission.Progress.Has("lesson:blink"), Is.True);
        await Beat("s5-3", 20100);
        _mission.Gate("InnerController").Affect();

        await Go(21600 * Pixel);
        Assert.That(_mission.Boss, Is.Not.Null);
        _mission.Hero.Restore(new Vector3(21600 * Pixel, 0, 0));
        _mission.Hero.TakeDamage(5000);
        Assert.That(_mission.Boss, Is.Null, "a defeat restarts the fight");
        await Go(21600 * Pixel);
        VossBoss boss = _mission.Boss;
        boss.TakeHit(1000);
        Assert.That(boss.Health, Is.EqualTo(VossBoss.MaxHealth), "out of reach until he recovers");
        boss.TakeReflected(1000);
        Assert.That(boss.Phase, Is.EqualTo(2));
        boss.TakeReflected(1000);
        Assert.That(boss.Health, Is.EqualTo(200), "pylons shield him");
        foreach (ShieldBeacon pylon in boss.Pylons)
            pylon.TakeHit(1000);
        boss.TakeReflected(1000);
        boss.TakeReflected(1000);
        Assert.That(_mission.Progress.Has("boss:voss"), Is.True);

        _mission.Control("CrossingControl").TakeHit(100);
        Assert.That(_mission.Progress.CanExtract, Is.True);
        await Go(27700 * Pixel);
        Assert.That(_mission.MissionComplete, Is.True);
    }

    /// <summary>Raises the Bulwark and carries the hero over a vent.</summary>
    private void Cross(float pixels)
    {
        _mission.Hero.Become("Surya Prime");
        float x = pixels * Pixel;
        _mission.Hero.Restore(new Vector3(x - 2, 0, 0));
        _mission.CheckCrossings();
        _mission.Hero.UseAbility();
        foreach (float offset in new[] { -1f, 0, 1, 2 })
        {
            _mission.Hero.Position = new Vector3(x + offset, 0, 0);
            _mission.CheckCrossings();
        }
        // A restore ends the Bulwark and its cooldown for the next crossing.
        _mission.Hero.Restore(_mission.Hero.Position);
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
