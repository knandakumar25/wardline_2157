using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>
/// The 3D Mission 2: the arrival cinematic holds it, recruits join and use their abilities, groups and spires
/// open the way, the battery falls and every rescue leads to extraction. The hero is moved by hand and
/// sentries are felled directly, so this is not a play-through.
/// </summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class WildfireStreetTests
{
    private WildfireStreet _mission;

    /// <summary>Loads a fresh mission and ends the arrival cinematic.</summary>
    [GdUnit4.BeforeTest]
    public async Task Load()
    {
        _mission = GD.Load<PackedScene>("res://scenes/prototype3d/mission2.tscn").Instantiate<WildfireStreet>();
        Root.AddChild(_mission);
        await Frames(2);
        Assert.That(_mission.Arriving, Is.True);
        Assert.That(_mission.GetTree().Paused, Is.True);
        _mission.GetNode("ConcreteWildfireIntro").EmitSignal(ConcreteWildfireIntro.SignalName.Finished);
        await Frames(2);
        Assert.That(_mission.Arriving, Is.False);
    }

    /// <summary>Removes the mission.</summary>
    [GdUnit4.AfterTest]
    public void Unload()
    {
        _mission.GetTree().Paused = false;
        _mission.Free();
    }

    /// <summary>The campaign's Mission 2 opens the 3D scene.</summary>
    [GdUnit4.TestCase]
    public void CampaignOpensTheThreeDimensionalMission() =>
        Assert.That(LevelCatalog.ScenePath(2), Is.EqualTo("res://scenes/prototype3d/mission2.tscn"));

    /// <summary>Oceanus joins, can be swapped to, and douses a fire that hurts while lit.</summary>
    [GdUnit4.TestCase]
    public async Task OceanusJoinsAndDousesFire()
    {
        Assert.That(_mission.Hero.Swap(), Is.False, "nobody to swap to yet");
        await Go(71);
        Assert.That(OperativeRoster.Current.IsUnlocked("Oceanus"), Is.True);
        await Frames(2);
        Assert.That(_mission.Hero.Swap(), Is.True);
        Assert.That(_mission.Hero.Profile.DisplayName, Is.EqualTo("Oceanus"));
        Assert.That(_mission.Hero.MaxHealth, Is.EqualTo(90));

        StreetGate fire = _mission.Gate("OceanusPracticeFire");
        float before = _mission.Hero.Shield;
        _mission.Hero.Position = fire.Position;
        await Frames(10);
        Assert.That(_mission.Hero.Shield, Is.LessThan(before));
        _mission.Hero.Position = fire.Position + new Vector3(-3, 0, 0);
        _mission.Hero.UseAbility();
        Assert.That(fire.Cleared, Is.True);
    }

    /// <summary>A shielded spire opens only after its defenders fall.</summary>
    [GdUnit4.TestCase]
    public async Task SpireShieldFallsWithItsDefenders()
    {
        ShieldBeacon spire = _mission.Spires[0];
        await Go(spire.Position.X - 3);
        Assert.That(spire.Shielded, Is.True);
        Fell("spire-street");
        await Frames(2);
        Assert.That(spire.Shielded, Is.False);
    }

    /// <summary>Defeat removes an unfinished group so it starts again.</summary>
    [GdUnit4.TestCase]
    public async Task DefeatResetsAnUnfinishedGroup()
    {
        await Go(15);
        Assert.That(_mission.Defenders("road-parry"), Has.Count.EqualTo(2));
        _mission.Hero.TakeDamage(5000);
        Assert.That(_mission.Defenders("road-parry"), Is.Empty);
    }

    /// <summary>A shell marks the ground in a lane and hurts a hero who stays on it.</summary>
    [GdUnit4.TestCase]
    public void ArtilleryStrikesItsMarker()
    {
        _mission.Hero.Position = new Vector3(35, 0, 0);
        _mission.Shell(4);
        Assert.That(_mission.Shelling, Is.True);
        _mission.Shell(3);
        Assert.That(_mission.Shelling, Is.False);
        Assert.That(_mission.Hero.Shield, Is.LessThan(_mission.Hero.MaxShield));
    }

    /// <summary>The whole route in order: rescues, spires, battery, final wall and extraction.</summary>
    [GdUnit4.TestCase]
    public async Task ObjectivesRunToCompletion()
    {
        await Go(71);
        await Go(120);
        Fell("residential-route");
        _mission.Gate("ResidentialRouteFire").Affect();
        await Frames(2);
        await Go(192);
        Fell("overpass-exit");
        _mission.Gate("OverpassRouteFire").Affect();
        await Frames(2);
        Assert.That(_mission.Progress.Has("route:overpass"), Is.True);

        string[] groups = { "spire-street", "spire-tower", "spire-courtyard" };
        for (int i = 0; i < 3; i++)
        {
            await Go(_mission.Spires[i].Position.X - 3);
            Fell(groups[i]);
            await Frames(2);
            _mission.Spires[i].TakeHit(1000);
        }
        Assert.That(_mission.Gate("Membrane").Cleared, Is.True);

        await Go(312);
        Assert.That(OperativeRoster.Current.IsUnlocked("Apex Titan"), Is.True);
        _mission.Core.TakeHit(1000);
        Assert.That(_mission.Core.Alive, Is.True, "shielded until both relays fall");
        foreach (ShieldBeacon relay in _mission.Relays)
            relay.TakeHit(1000);
        _mission.Core.TakeHit(1000);
        Assert.That(_mission.Progress.Has("battery:core"), Is.True);

        _mission.Gate("MembraneRubble").Affect();
        await Go(415);
        await Go(422);
        Fell("extraction-guard");
        for (int i = 0; i < 1500 && _mission.Progress.Rescued < 3; i++)
            await Frames(1);
        Assert.That(_mission.Progress.Rescued, Is.EqualTo(3));
        await Go(439);
        Assert.That(_mission.MissionComplete, Is.True);
    }

    /// <summary>Destroys every sentry of a group.</summary>
    private void Fell(string group)
    {
        Assert.That(_mission.Defenders(group), Is.Not.Empty, group);
        foreach (SentryRobot sentry in _mission.Defenders(group).ToArray())
            sentry.TakeHit(10000);
        // As in Go: a drawn frame may not happen before the next assertion.
        _mission.Collect();
    }

    /// <summary>Moves the hero along the street with everyone else held still, then lets the mission react.</summary>
    private async Task Go(float x)
    {
        _mission.Hero.Restore(new Vector3(x, 0, 0));
        await Frames(2);
        foreach (SentryRobot sentry in _mission.GetChildren().OfType<SentryRobot>())
            sentry.ProcessMode = Node.ProcessModeEnum.Disabled;
        // Physics frames can pass without a drawn frame, so ask the mission to look now.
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
