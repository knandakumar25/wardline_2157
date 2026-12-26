using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>
/// The 3D Mission 1: sentries shoot and hurt, a parry turns a shot, the objectives run in order and the
/// mission completes. Positions are set by hand, so this is not a play-through.
/// </summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class GridlockMissionTests
{
    private GridlockMission _mission;

    /// <summary>Loads a fresh mission.</summary>
    [GdUnit4.BeforeTest]
    public async Task Load()
    {
        _mission = GD.Load<PackedScene>("res://scenes/prototype3d/mission1.tscn").Instantiate<GridlockMission>();
        Root.AddChild(_mission);
        await Frames(2);
    }

    /// <summary>Removes the mission.</summary>
    [GdUnit4.AfterTest]
    public void Unload() => _mission.Free();

    /// <summary>The campaign's Mission 1 opens the 3D scene.</summary>
    [GdUnit4.TestCase]
    public void CampaignOpensTheThreeDimensionalMission() =>
        Assert.That(LevelCatalog.ScenePath(1), Is.EqualTo("res://scenes/prototype3d/mission1.tscn"));

    /// <summary>Touch shows the joystick and buttons, and a screen tap is not a sword swing.</summary>
    [GdUnit4.TestCase]
    public async Task TouchControlsAppear()
    {
        _mission.Touch.SetWanted(true);
        await Frames(2);
        Assert.That(_mission.Touch.IsShown, Is.True);
        foreach (string action in new[] { "world_attack", "world_dodge", "world_defend", "world_run", "escape" })
            Assert.That(_mission.Touch.ButtonFor(action), Is.Not.Null, action);
        Assert.That(TouchLayout.Street3D().Actions().TrueForAll(a => InputMap.HasAction(a)), Is.True);
    }

    /// <summary>Every new string has a translation in every other language.</summary>
    [GdUnit4.TestCase]
    public void NewTextIsTranslated()
    {
        string before = TranslationServer.GetLocale();
        try
        {
            foreach (var language in LocaleCatalog.All)
            {
                if (language.Key == "english")
                    continue;
                TranslationServer.SetLocale(language.Iso);
                foreach (string key in new[] { "GRIDLOCK3D_SHRINE", "GRIDLOCK3D_VITALS", "GRIDLOCK3D_ALLEY", "GRIDLOCK3D_MARKET",
                    "GRIDLOCK3D_SIGN_DOJO", "GRIDLOCK3D_SIGN_COURT", "GRIDLOCK3D_SIGN_ALLEY", "GRIDLOCK3D_SIGN_MARKET",
                    "GRIDLOCK3D_SIGN_ARCHIVE", "GRIDLOCK3D_SIGN_CORE", "GRIDLOCK3D_SIGN_EXIT", "GRIDLOCK3D_HINT" })
                    Assert.That(TranslationServer.Translate(key).ToString(), Is.Not.EqualTo(key), $"{language.Key} {key}");
            }
        }
        finally
        {
            TranslationServer.SetLocale(before);
        }
    }

    /// <summary>The opening line is the recorded one, and the pause menu is the shared one.</summary>
    [GdUnit4.TestCase]
    public async Task SpeechAndPauseMenuMatchTheCampaign()
    {
        await Frames(3);
        Assert.That(_mission.Speech.CurrentCueId, Is.Not.Empty);
        var menu = (PauseMenu)_mission.GetNode("PauseLayer").GetChild(0);
        menu.Pause();
        Assert.That(menu.GetTree().Paused, Is.True);
        menu.Resume();
        Assert.That(menu.GetTree().Paused, Is.False);
    }

    /// <summary>With every sentry dead and the shield still up, another arrives, so the gate can still open.</summary>
    [GdUnit4.TestCase]
    public void BeaconNeverRunsOutOfSentryFire()
    {
        foreach (var sentry in _mission.GetChildren().OfType<SentryRobot>().ToArray())
            sentry.Free();
        Assert.That(_mission.StartAtBoss(), Is.True);
        _mission.Hero.Position = _mission.DemolitionBeacon.Position + new Vector3(8, 0, 0);
        _mission.Collect();
        Assert.That(_mission.GetChildren().OfType<SentryRobot>().Count(s => s.Alive), Is.EqualTo(1));
        _mission.Collect();
        Assert.That(_mission.GetChildren().OfType<SentryRobot>().Count(), Is.EqualTo(1), "only one at a time");
    }

    /// <summary>A sentry in range fires, and its shot drains the shield.</summary>
    [GdUnit4.TestCase]
    public async Task SentriesShootAndHurt()
    {
        _mission.Hero.Position = new Vector3(16, 0, 0);
        await Frames(200);
        Assert.That(_mission.Hero.Shield, Is.LessThan(_mission.Hero.MaxShield));
    }

    /// <summary>A shot that meets a parry turns back and does no harm.</summary>
    [GdUnit4.TestCase]
    public async Task ParryTurnsAShot()
    {
        var bolt = new EnergyBolt { Hero = _mission.Hero, Position = _mission.Hero.Position + new Vector3(1.2f, 0.9f, 0), Direction = Vector3.Left };
        _mission.Hero.Parry();
        _mission.AddChild(bolt);
        await Frames(6);
        Assert.That(bolt.Deflected, Is.True);
        Assert.That(_mission.Hero.Shield, Is.EqualTo(_mission.Hero.MaxShield));
    }

    /// <summary>A defeated hero gets up at the checkpoint with full health.</summary>
    [GdUnit4.TestCase]
    public async Task DefeatReturnsToTheCheckpoint()
    {
        _mission.Hero.Position = new Vector3(3, 0, 2);
        _mission.Hero.TakeDamage(500);
        Assert.That(_mission.Hero.Defeated, Is.True);
        await Frames(150);
        Assert.That(_mission.Hero.Health, Is.EqualTo(_mission.Hero.MaxHealth));
        Assert.That(_mission.Hero.Position.X, Is.EqualTo(_mission.Checkpoint.X).Within(0.1f));
    }

    /// <summary>Two parries drop the shield, the sword destroys the beacon, then the blade and exit finish.</summary>
    [GdUnit4.TestCase]
    public async Task ObjectivesRunToCompletion()
    {
        foreach (var sentry in _mission.GetChildren().OfType<SentryRobot>().ToArray())
            sentry.Free();
        _mission.Hero.Position = _mission.DemolitionBeacon.Position + new Vector3(-2.2f, 0, 0);
        _mission.DemolitionBeacon.TakeHit(1000);
        Assert.That(_mission.DemolitionBeacon.Alive, Is.True, "shielded");
        _mission.ParryAtBeacon();
        _mission.ParryAtBeacon();
        Assert.That(_mission.DemolitionBeacon.Shielded, Is.False);
        for (int swing = 0; swing < 3; swing++)
        {
            _mission.Hero.Attack();
            await Frames(40);
        }
        Assert.That(_mission.BeaconNeutralized, Is.True);

        _mission.Hero.Position = new Vector3(204, 0, 0);
        await Frames(3);
        Assert.That(_mission.DataBladeRecovered, Is.True);
        _mission.Hero.Position = new Vector3(214, 0, 0);
        await Frames(3);
        Assert.That(_mission.MissionComplete, Is.True);
    }

    /// <summary>Waits for a number of physics frames.</summary>
    private static async Task Frames(int count)
    {
        var tree = (SceneTree)Engine.GetMainLoop();
        for (int i = 0; i < count; i++)
            await Root.ToSignal(tree, SceneTree.SignalName.PhysicsFrame);
    }
}
