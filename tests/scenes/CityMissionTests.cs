using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>The city operation missions' definitions: ids, bounds, positions and texts.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class CityMissionTests
{
    /// <summary>Frees the missions.</summary>
    [GdUnit4.AfterTest]
    public void After() => Cleanup();

    /// <summary>One of each concrete city operation.</summary>
    private static List<CityOperationMission> Missions() => typeof(CityOperationMission).Assembly.GetTypes()
        .Where(type => !type.IsAbstract && type.IsSubclassOf(typeof(CityOperationMission)))
        .Select(type => Own((CityOperationMission)Activator.CreateInstance(type)!)).ToList();

    /// <summary>Every operation has a unique id, texts, a start inside its world and an exit east of its beacon.</summary>
    [GdUnit4.TestCase]
    public void Definitions()
    {
        var ids = new HashSet<string>();
        foreach (var mission in Missions())
        {
            string name = mission.GetType().Name, id = Get<string>(mission, "OperationId");
            Assert.That(Get<bool>(mission, "IsCityOperation"), Is.True, name);
            Assert.That(Get<int>(mission, "MissionNumber"), Is.EqualTo(0), name);
            Assert.That(id, Does.StartWith("op_").Or.StartWith("side_op_"), name);
            Assert.That(ids.Add(id), Is.True, name);
            Assert.That(Get<string>(mission, "CityOperationTitle"), Is.Not.Empty, name);
            Assert.That((string)Call(mission, "IntroLine"), Is.Not.Empty, name);
            Assert.That(Get<string>(mission, "CompletionLine"), Does.StartWith("OPERATION COMPLETE"), name);
            var start = Get<Vector2>(mission, "StartPosition");
            Assert.That(Get<Rect2I>(mission, "WorldBounds").HasPoint(new Vector2I((int)start.X, (int)start.Y)), Is.True, name);
            if (mission is not BeaconOperationMission) continue;
            var beacon = Get<Vector2>(mission, "BeaconPosition");
            Assert.That(Get<Vector2>(mission, "ExitPosition").X, Is.GreaterThan(beacon.X), name);
            Assert.That(Get<float>(mission, "BeaconZoneX"), Is.LessThan(beacon.X), name);
            Assert.That(Get<string>(mission, "ApproachObjective"), Is.Not.Empty, name);
            Assert.That(Get<string>(mission, "BeaconObjective"), Is.Not.Empty, name);
        }
        Assert.That(ids.Count, Is.EqualTo(16));
    }

    /// <summary>Shrines are named checkpoints inside the world.</summary>
    [GdUnit4.TestCase]
    public void Shrines()
    {
        foreach (var mission in Missions())
            foreach (var (name, position) in Get<IEnumerable<(string Name, Vector2 Position)>>(mission, "Shrines"))
            {
                Assert.That(name, Does.StartWith("Checkpoint"));
                Assert.That(Get<Rect2I>(mission, "WorldBounds").HasPoint(new Vector2I((int)position.X, (int)position.Y)), Is.True, name);
            }
    }

    /// <summary>The Luanda geometry builds twelve static platforms into the world node.</summary>
    [GdUnit4.TestCase]
    public void GeometryBuildsIntoWorld()
    {
        var mission = Own(new LuandaPowerStationMission());
        var world = new Node2D();
        var actors = new Node2D();
        mission.AddChild(world);
        mission.AddChild(actors);
        Set(mission, "World", world);
        Set(mission, "Actors", actors);
        Call(mission, "BuildGeometry");
        Assert.That(world.GetChildren().Count(child => child is PalacePlatform), Is.EqualTo(12));
    }
}
