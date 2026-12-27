using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>The city operations in 3D, in unsaved preview: table, scenes, beacon, gate and results.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class OperationStreetTests
{
    private int _session;

    /// <summary>Selects no campaign, so nothing is saved.</summary>
    [GdUnit4.BeforeTest]
    public void Before()
    {
        Cleanup();
        _session = Autoload<SessionManager>("SessionManager").CurrentSessionId;
        Autoload<SessionManager>("SessionManager").CurrentSessionId = -1;
    }

    /// <summary>Frees the street and restores the selection.</summary>
    [GdUnit4.AfterTest]
    public async Task After()
    {
        Cleanup();
        await Frames();
        Autoload<SessionManager>("SessionManager").CurrentSessionId = _session;
    }

    /// <summary>The 3D table carries the same text and positions as each 2D operation.</summary>
    [GdUnit4.TestCase]
    public void TableMatchesTheTwoDimensionalOperations()
    {
        var missions = typeof(CityOperationMission).Assembly.GetTypes()
            .Where(type => !type.IsAbstract && type.IsSubclassOf(typeof(CityOperationMission))).ToList();
        Assert.That(StreetOperations.All.Count, Is.EqualTo(missions.Count));
        foreach (var type in missions)
        {
            var mission = Own((CityOperationMission)System.Activator.CreateInstance(type)!);
            StreetOperation spec = StreetOperations.All[Get<string>(mission, "OperationId")];
            Assert.That(Get<string>(mission, "CityOperationTitle"), Is.EqualTo(spec.Title), type.Name);
            Assert.That((string)Call(mission, "IntroLine"), Is.EqualTo(spec.Intro), type.Name);
            Assert.That(Get<string>(mission, "CompletionLine"), Is.EqualTo(spec.Completion), type.Name);
            Assert.That(Get<Vector2>(mission, "StartPosition").X, Is.EqualTo(spec.Start), type.Name);
            Assert.That(Get<System.Collections.Generic.IEnumerable<(string Name, Vector2 Position)>>(mission, "Shrines").Select(s => s.Position.X),
                Is.EqualTo(spec.Shrines), type.Name);
            if (mission is not BeaconOperationMission) continue;
            Assert.That(Get<Vector2>(mission, "BeaconPosition").X, Is.EqualTo(spec.Beacon), type.Name);
            Assert.That(Get<Vector2>(mission, "ExitPosition").X, Is.EqualTo(spec.Exit), type.Name);
            Assert.That(Get<float>(mission, "BeaconZoneX"), Is.EqualTo(spec.Zone), type.Name);
            Assert.That(Get<string>(mission, "ApproachObjective"), Is.EqualTo(spec.Approach), type.Name);
            Assert.That(Get<string>(mission, "BeaconObjective"), Is.EqualTo(spec.Near), type.Name);
        }
    }

    /// <summary>Every operation the world offers loads in 3D, and the beacon then exit reach the results.</summary>
    [GdUnit4.TestCase]
    public async Task EveryOperationInTheWorldCanBeFinished()
    {
        string[] paths = SideOperationPaths();
        Assert.That(paths.Length, Is.EqualTo(StreetOperations.All.Count));
        foreach (string path in paths)
        {
            var street = (OperationStreet)Load(path);
            await Frames(3);
            float exit = (street.Spec.Exit - street.Spec.Start) / 80 + 2;
            street.Hero.Position = new Vector3(exit, 0, 0);
            street.Collect();
            Assert.That(street.MissionComplete, Is.False, path + ": finished with the beacon standing");
            street.Beacon.TakeHit(1000);
            Assert.That(street.BeaconDestroyed, Is.True, path);
            Assert.That(street.Gate("OperationGate").Solid, Is.False, path);
            street.Collect();
            await Frames();
            Assert.That(street.FindChild("ResultsPanel", true, false), Is.Not.Null, path);
            Cleanup();
            await Frames();
        }
    }

    /// <summary>The scene paths the city content points at.</summary>
    private static string[] SideOperationPaths() => CityRegistry.All.SelectMany(city => city.Content.Operations)
        .Select(o => o.ScenePath).Distinct().ToArray();
}
