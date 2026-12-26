using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using Wardline;
using System.Collections.Generic;
using System.Linq;

namespace AxiomForce.Tests;

/// <summary>
/// Proves the optional side missions: which operations exist, that their ids and scenes are consistent, and that the
/// "Side missions" list offers only what the player can start and has earned access to. Pure data checks; the
/// screen and the save write are covered by the scene and transaction tests.
/// </summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class SideMissionsTests
{
    /// <summary>The six new side levels: four in Los Angeles, then Beirut's and the Mothership's second operations.</summary>
    private static readonly string[] NewOperationIds =
    {
        "side_op_floodgate_sluice", "side_op_storm_observatory", "side_op_palace_vault", "side_op_solar_station_purge",
        "op_beirut_2", "op_mothership_2",
    };

    /// <summary>A save record with the given last-cleared mission and operation clears, everything else neutral.</summary>
    private static WorldSave Record(int mission, Dictionary<string, int>? clears = null) =>
        Built(mission, clears);

    /// <summary>Builds the record above.</summary>
    private static WorldSave Built(int mission, Dictionary<string, int>? clears)
    {
        var save = new WorldSave { World = "world", Mission = mission, Operative = "Cyber Shogun" };
        foreach (var (operation, count) in clears ?? new Dictionary<string, int>())
            save.OperationClears[operation] = count;
        return save;
    }

    /// <summary>The game folder (the one that holds project.godot), found by walking up from the test output.</summary>
    private static string Root()
    {
        var dir = new System.IO.DirectoryInfo(System.AppContext.BaseDirectory);
        while (dir != null && !System.IO.File.Exists(System.IO.Path.Combine(dir.FullName, "project.godot"))) dir = dir.Parent;
        return dir!.FullName;
    }

    /// <summary>Every operation id across all places, including the six new ones, is unique.</summary>
    [GdUnit4.TestCase]
    public void OperationIdsAreUniqueAcrossAllPlaces()
    {
        var ids = CityRegistry.All.SelectMany(c => c.Content.Operations).Select(o => o.Id).ToList();
        Assert.That(ids, Is.Unique);
        foreach (var id in NewOperationIds) Assert.That(ids, Does.Contain(id), id);
        Assert.That(ids.Count, Is.EqualTo(CityRegistry.All.Count - 1 + 4 + 2), "one operation per other place, plus the four built Los Angeles levels and two second operations.");
    }

    /// <summary>Only the four built Los Angeles operations are playable there; the other twelve stay catalog data.</summary>
    [GdUnit4.TestCase]
    public void LosAngelesOffersExactlyTheFourBuiltOperations()
    {
        var ids = WorldCatalog.Definition.Content.Operations.Select(o => o.Id).ToList();
        Assert.That(ids, Is.EquivalentTo(WorldContentCatalog.BuiltSideOperationIds));
        Assert.That(WorldContentCatalog.SideOperations.Count, Is.EqualTo(16), "The catalog keeps all 16 entries.");
    }

    /// <summary>Beirut and the Mothership each have a second operation whose terminal stands apart from the first.</summary>
    [GdUnit4.TestCase]
    public void SecondOperationsStandApartFromTheFirst()
    {
        foreach (var city in new[] { BeirutCity.Definition, MothershipCity.Definition })
        {
            var ops = city.Content.Operations;
            Assert.That(ops.Count, Is.EqualTo(2), city.Id);
            Assert.That(ops[0].TerminalLocation.Distance(ops[1].TerminalLocation), Is.GreaterThan(100), city.Id);
        }
    }

    /// <summary>No record, or Mission 1 not yet cleared, means an empty list.</summary>
    [GdUnit4.TestCase]
    public void ListIsEmptyBeforeMissionOneIsCleared()
    {
        Assert.That(SideMissionList.Entries(null, _ => true, _ => null), Is.Empty);
        Assert.That(SideMissionList.Entries(Record(0), _ => true, _ => null), Is.Empty);
    }

    /// <summary>After Mission 1 the four Los Angeles levels are listed, with their saved clear counts.</summary>
    [GdUnit4.TestCase]
    public void ListShowsTheLosAngelesLevelsWithClearCounts()
    {
        var list = SideMissionList.Entries(Record(1, new() { ["side_op_palace_vault"] = 3 }), _ => false, _ => null);
        Assert.That(list.Select(e => e.Operation.Id), Is.EquivalentTo(WorldContentCatalog.BuiltSideOperationIds));
        Assert.That(list.Single(e => e.Operation.Id == "side_op_palace_vault").Clears, Is.EqualTo(3));
        Assert.That(list.Single(e => e.Operation.Id == "side_op_storm_observatory").Clears, Is.EqualTo(0));
    }

    /// <summary>A place never visited has no record, so its levels are hidden even when it is open.</summary>
    [GdUnit4.TestCase]
    public void UnvisitedPlacesAreHidden()
    {
        var list = SideMissionList.Entries(Record(12), _ => true, _ => null);
        Assert.That(list.All(e => e.City == WorldCatalog.Definition), Is.True);
    }

    /// <summary>The late-game places appear only once the final mission is cleared and the place has been visited.</summary>
    [GdUnit4.TestCase]
    public void LateGamePlacesNeedTheFinalMissionAndAVisit()
    {
        WorldSave? Visited(WorldDefinition c) => Record(1, new() { ["op_mothership_2"] = 1 });
        var before = SideMissionList.Entries(Record(LevelCatalog.Count - 1), _ => true, Visited);
        Assert.That(before.Any(e => e.City == MothershipCity.Definition), Is.False);
        var after = SideMissionList.Entries(Record(LevelCatalog.Count), _ => true, Visited);
        var mothership = after.Where(e => e.City == MothershipCity.Definition).ToList();
        Assert.That(mothership.Select(e => e.Operation.Id), Is.EquivalentTo(new[] { "op_mothership", "op_mothership_2" }));
        Assert.That(mothership.Single(e => e.Operation.Id == "op_mothership_2").Clears, Is.EqualTo(1));
    }

    /// <summary>An operative-locked place stays hidden until that operative has joined.</summary>
    [GdUnit4.TestCase]
    public void OperativePlacesNeedTheirOperative()
    {
        WorldSave? Visited(WorldDefinition c) => Record(1);
        var without = SideMissionList.Entries(Record(1), _ => false, Visited);
        var with = SideMissionList.Entries(Record(1), _ => true, Visited);
        Assert.That(without.Any(e => e.City == BeirutCity.Definition), Is.False);
        Assert.That(with.Count(e => e.City == BeirutCity.Definition), Is.EqualTo(2));
    }

    /// <summary>Each operation's scene is a gameplay scene file that exists on disk.</summary>
    [GdUnit4.TestCase]
    public void EveryOperationSceneFileExists()
    {
        foreach (var (city, op) in CityRegistry.All.SelectMany(c => c.Content.Operations.Select(o => (c, o))))
        {
            string file = System.IO.Path.Combine(Root(), op.ScenePath.Replace("res://", ""));
            Assert.That(System.IO.File.Exists(file), Is.True, $"{city.Id}: {op.Id} -> {file}");
        }
    }
}
