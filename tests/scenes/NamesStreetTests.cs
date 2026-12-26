using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>
/// The 3D Mission 5: consoles waiting their turn and the whole route through all seventeen sentry groups. The
/// hero is moved by hand and sentries, barriers and consoles are triggered directly, so this is not a
/// play-through; in particular scanner timing and whether each group can be reached on foot are not tried.
/// </summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class NamesStreetTests
{
    private const float Pixel = 1 / 80f;
    private NamesStreet _mission;

    /// <summary>Loads a fresh mission.</summary>
    [GdUnit4.BeforeTest]
    public async Task Load()
    {
        _mission = GD.Load<PackedScene>("res://scenes/prototype3d/mission5.tscn").Instantiate<NamesStreet>();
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

    /// <summary>The campaign's Mission 5 opens the 3D scene.</summary>
    [GdUnit4.TestCase]
    public void CampaignOpensTheThreeDimensionalMission() =>
        Assert.That(LevelCatalog.ScenePath(5), Is.EqualTo("res://scenes/prototype3d/mission5.tscn"));

    /// <summary>A console ignores strikes before its turn.</summary>
    [GdUnit4.TestCase]
    public void ConsolesWaitForTheirTurn()
    {
        _mission.Console("commit").TakeHit(100);
        Assert.That(_mission.Console("commit").Alive, Is.True);
    }

    /// <summary>Every objective in order, to the result.</summary>
    [GdUnit4.TestCase]
    public async Task ObjectivesRunToCompletion()
    {
        await Beat("service1", 2500);
        await Beat("service2", 3800);
        _mission.Hero.Become("Mirage Blade");
        _mission.Hero.Restore(new Vector3(3950 * Pixel - 1, 0, 0));
        _mission.Hero.UseAbility();
        Assert.That(_mission.Progress.Has("phase"), Is.True);
        await Beat("hall1", 5000);
        await Beat("hall2", 6500);
        await Beat("hall3", 7700);
        _mission.Gate("SignalLock").Affect();
        await Beat("utility1", 9400);
        await Beat("utility2", 10700);
        _mission.Gate("CoolantIntake").Affect();
        await Beat("utility3", 11700);
        _mission.Gate("MaintenanceWall").Affect();
        foreach ((string set, float first, float second, string record, float console) in new[]
                 { ("1", 13300f, 14600f, "record:1", 13900f), ("2", 15700f, 17000f, "record:2", 16350f), ("3", 17900f, 19200f, "record:3", 18300f) })
        {
            await Beat($"archive{set}a", first);
            await Beat($"archive{set}b", second);
            await Go(console * Pixel);
            _mission.Console(record).TakeHit(10);
            Assert.That(_mission.Progress.Has(record), Is.True, record);
        }
        await Go(20300 * Pixel);
        _mission.Console("isolate").TakeHit(10);
        await Beat("core1", 21400);
        await Beat("core2", 22500);
        await Beat("core3", 23400);
        await Go(25000 * Pixel);
        _mission.Console("commit").TakeHit(10);
        Assert.That(_mission.Progress.Has("commit"), Is.True);
        await Go(27700 * Pixel);
        Assert.That(_mission.MissionComplete, Is.True);
        await Frames(2);
        Assert.That(_mission.GetNodeOrNull("NamesWithoutNumbersAftermath"), Is.Not.Null, "the ending cutscene");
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
