using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>
/// The 3D Mission 3: abilities count only when their objective is due, curtains stop everyone but a phasing
/// hero, and the whole route reaches extraction. The hero is moved by hand, abilities that open barriers are
/// applied to the barrier directly and sentries are felled directly, so this is not a play-through.
/// </summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class NeonRustStreetTests
{
    private const float Pixel = 1 / 80f;
    private NeonRustStreet _mission;

    /// <summary>Loads a fresh mission and ends the arrival cinematic.</summary>
    [GdUnit4.BeforeTest]
    public async Task Load()
    {
        _mission = GD.Load<PackedScene>("res://scenes/prototype3d/mission3.tscn").Instantiate<NeonRustStreet>();
        Root.AddChild(_mission);
        await Frames(2);
        _mission.GetNode("NeonRustIntro").EmitSignal(NeonRustIntro.SignalName.Finished);
        await Frames(2);
    }

    /// <summary>Removes the mission.</summary>
    [GdUnit4.AfterTest]
    public void Unload()
    {
        _mission.GetTree().Paused = false;
        _mission.Free();
    }

    /// <summary>The campaign's Mission 3 opens the 3D scene with the earlier recruits in the squad.</summary>
    [GdUnit4.TestCase]
    public void CampaignOpensTheThreeDimensionalMission()
    {
        Assert.That(LevelCatalog.ScenePath(3), Is.EqualTo("res://scenes/prototype3d/mission3.tscn"));
        Assert.That(OperativeRoster.Current.Available(), Has.Count.EqualTo(3));
    }

    /// <summary>The district signs have a translation in every other language.</summary>
    [GdUnit4.TestCase]
    public void SignsAreTranslated()
    {
        string before = TranslationServer.GetLocale();
        try
        {
            foreach (var language in LocaleCatalog.All.Where(l => l.Key != "english"))
            {
                TranslationServer.SetLocale(language.Iso);
                foreach (string sign in new[] { "SCRAPYARD", "RUNOFF", "WEST_UPLINK", "EAST_UPLINK", "COMM_RELAY" })
                    Assert.That(TranslationServer.Translate("NR3D_SIGN_" + sign).ToString(), Is.Not.EqualTo("NR3D_SIGN_" + sign), $"{language.Key} {sign}");
            }
        }
        finally
        {
            TranslationServer.SetLocale(before);
        }
    }

    /// <summary>A target stays shut until its defenders are beaten.</summary>
    [GdUnit4.TestCase]
    public void TargetsWaitForTheirTurn()
    {
        StreetGate freight = _mission.Gate("FreightShipment");
        freight.Affect();
        Assert.That(freight.Cleared, Is.False);
    }

    /// <summary>A curtain turns a roll back; Mirage's blink crosses it.</summary>
    [GdUnit4.TestCase]
    public async Task OnlyPhaseBlinkCrossesACurtain()
    {
        float curtain = 43800 * Pixel;
        _mission.Hero.Restore(new Vector3(curtain, 0, 0));
        await Frames(3);
        Assert.That(_mission.Hero.Position.X, Is.Not.EqualTo(curtain).Within(0.5f));

        OperativeRoster.Current.Unlock("Mirage Blade");
        _mission.Hero.Become("Mirage Blade");
        _mission.Hero.Restore(new Vector3(curtain - 1, 0, 0));
        _mission.Hero.UseAbility();
        await Frames(3);
        Assert.That(_mission.Hero.Position.X, Is.GreaterThan(curtain + 0.5f));
    }

    /// <summary>The whole route: shipments, uplinks, relay, blackout, Mirage's lesson and extraction.</summary>
    [GdUnit4.TestCase]
    public async Task ObjectivesRunToCompletion()
    {
        await Open("CollapsedWall");
        await Beat("s2-4", 10600);
        await Open("FreightShipment");
        await Beat("s3-3", 16200);
        await Open("RunoffShipment");
        await Go(18700 * Pixel);
        Assert.That(_mission.Recruited("Aura Phoenicia"), Is.True);
        await Open("AuraPracticeLock");
        await Beat("s5-4", 26500);
        await Open("HarmonicShipment");
        await Open("WestUplink");
        await Beat("s6-5", 33800);
        await Open("EastUplink");
        await Beat("s7-1", 35400);
        await Beat("s7-2", 36400);
        await Open("WestCoupler");
        await Beat("s7-3", 37400);
        await Open("EastCoupler");
        await Beat("s7-4", 38200);
        await Beat("s7-5", 39000);
        await Open("CommRelay");
        Assert.That(_mission.Progress.CommsBlackedOut, Is.True);

        await Go(40150 * Pixel);
        _mission.Hero.Become("Mirage Blade");
        _mission.Hero.Restore(new Vector3(40500 * Pixel - 1, 0, 0));
        _mission.Hero.UseAbility();
        await Frames(2);
        Assert.That(_mission.Progress.Has("lesson:mirage"), Is.True);
        await Go(47700 * Pixel);
        Assert.That(_mission.MissionComplete, Is.True);
    }

    /// <summary>Applies the matching ability to a target.</summary>
    private async Task Open(string name)
    {
        _mission.Gate(name).Affect();
        Assert.That(_mission.Gate(name).Cleared, Is.True, name);
        await Frames(1);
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

    /// <summary>Clears the street of other sentries, moves the hero and lets the mission react.</summary>
    private async Task Go(float x)
    {
        _mission.Hero.Restore(new Vector3(x, 0, 0));
        foreach (SentryRobot sentry in _mission.GetChildren().OfType<SentryRobot>())
            sentry.ProcessMode = Node.ProcessModeEnum.Disabled;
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
