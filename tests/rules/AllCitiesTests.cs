using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using Wardline;
using static Wardline.SaveStore;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace AxiomForce.Tests;

/// <summary>Runs the authored-data rules over every city outside Los Angeles, so a new city can't skip them.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class AllCitiesTests
{
    /// <summary>Every compact city.</summary>
    public static IEnumerable<WorldDefinition> Cities => CityRegistry.All.Where(c => c != WorldCatalog.Definition);
    /// <summary>The cities opened by a home operative. The post-campaign cities have none and open by mission instead.</summary>
    public static IEnumerable<WorldDefinition> OperativeCities => Cities.Where(c => !string.IsNullOrEmpty(c.UnlockOperative));
    /// <summary>The cities opened by reaching a campaign mission.</summary>
    public static IEnumerable<WorldDefinition> MissionCities => Cities.Where(c => c.UnlockAfterMission > 0);
    /// <summary>Words naming places of worship or memorials, which must never be combat sites.</summary>
    private static readonly string[] Protected = { "temple", "shrine", "mosque", "church", "cathedral", "synagogue", "memorial", "heiau" };

    private static void AssertStandable(WorldDefinition city, WorldPoint p, string what)
    {
        Assert.That(city.InBounds(p), Is.True, $"{city.Id} {what} out of bounds: {p}");
        Assert.That(city.Water(p), Is.False, $"{city.Id} {what} in water: {p}");
    }

    [GdUnit4.TestCase]
    [GdUnit4.DataPoint(nameof(Cities))]
    public void EveryDistrictIsPopulatedAndAuthoredPointsAreStandable(WorldDefinition city)
    {
        Assert.That(city.Size, Is.EqualTo(32000));
        Assert.That(city.Stations, Has.Count.EqualTo(16));
        foreach (var region in city.Regions)
        {
            Assert.That(city.Content.Quests.Count(q => q.RegionId == region.Id), Is.EqualTo(2), region.Name);
            Assert.That(city.Content.Residents.Count(r => r.RegionId == region.Id), Is.EqualTo(2), region.Name);
            Assert.That(city.Landmarks.Count(l => city.RegionAt(l.Position).Id == region.Id), Is.EqualTo(2), region.Name);
        }
        AssertStandable(city, city.Skyport, "skyport");
        Assert.That(city.Arterial(city.Skyport), Is.True);
        foreach (var s in city.Stations) AssertStandable(city, s.Position, $"station {s.Id}");
        foreach (var l in city.Landmarks)
        {
            AssertStandable(city, l.Position, l.Name);
            Assert.That(Protected.Any(w => l.Name.Contains(w, System.StringComparison.OrdinalIgnoreCase)), Is.False, $"{l.Name}: landmarks stand beside fights, so none may be a place of worship or memorial");
        }
        foreach (var quest in city.Content.Quests)
            foreach (var o in quest.Objectives)
            {
                AssertStandable(city, o.TargetLocation, o.Id);
                Assert.That(city.RegionAt(o.TargetLocation).Id, Is.EqualTo(quest.RegionId), o.Id);
                if (o.Type != ObjectiveType.DefeatHostiles) Assert.That(WorldDialogueCatalog.HasAuthoredLines(o.Id), Is.True, o.Id);
                else Assert.That(Protected.Any(w => o.Description.Contains(w, System.StringComparison.OrdinalIgnoreCase)), Is.False, o.Id);
            }
        foreach (var r in city.Content.Residents) { AssertStandable(city, r.DayLocation, r.Id); AssertStandable(city, r.EveningLocation, r.Id); }
        foreach (var i in city.Content.Interiors) AssertStandable(city, i.EntranceLocation, i.Id);
        foreach (var o in city.Content.Operations) { AssertStandable(city, o.TerminalLocation, o.Id); Assert.That(city.RegionAt(o.TerminalLocation).Id, Is.EqualTo(o.RegionId), o.Id); }
    }

    /// <summary>The fence keeps every authored place and the four hub stations, and shuts out the rest.</summary>
    [GdUnit4.TestCase]
    [GdUnit4.DataPoint(nameof(Cities))]
    public void EverythingToDoIsInsideTheReachableSquare(WorldDefinition city)
    {
        Assert.That(city.PlaySize, Is.EqualTo(10000), city.Id);
        foreach (var p in city.ClearAreas.Concat(city.Landmarks.Select(l => l.Position)).Append(city.Skyport))
            Assert.That(city.Playable(p), $"{city.Id}: {p}");
        Assert.That(city.Stations.Count(s => city.Playable(s.Position)), Is.EqualTo(4), city.Id);
        Assert.That(city.Playable(new WorldPoint(5000, 5000)), Is.False, city.Id);
        Assert.That(city.InBounds(new WorldPoint(5000, 5000)), Is.True, "old saves stay readable");
    }

    [GdUnit4.TestCase]
    [GdUnit4.DataPoint(nameof(Cities))]
    public void GeneratedPropsNeverCoverAuthoredPlaces(WorldDefinition city)
    {
        foreach (var point in city.ClearAreas)
        {
            var chunk = WorldGeneration.Generate(point.Chunk(), city);
            foreach (var prop in chunk.Props)
                Assert.That(new WorldPoint(chunk.Address.X * 128 + prop.X, chunk.Address.Y * 128 + prop.Y).Distance(point), Is.GreaterThanOrEqualTo(32), city.Id);
        }
    }

    [GdUnit4.TestCase]
    [GdUnit4.DataPoint(nameof(Cities))]
    public void AllQuestsCanBeCompletedInOrder(WorldDefinition city)
    {
        var state = WorldSave.ArrivalIn(city, 3, OperativeRoster.Starter);
        var done = new HashSet<string>();
        for (int pass = 0; pass < 16 && done.Count < 8; pass++)
            foreach (var quest in city.Content.Quests.Where(q => !done.Contains(q.Id) && WorldQuestRules.IsAvailable(q, state, 5, _ => true)).ToArray())
            {
                state = state.WithQuestCompleted(quest.Id, quest.BranchChoices?.FirstOrDefault()?.ChoiceId);
                done.Add(quest.Id);
            }
        Assert.That(done, Has.Count.EqualTo(8), city.Id);
        // Only a city with a home operative owes that operative a story.
        if (!string.IsNullOrEmpty(city.UnlockOperative))
            Assert.That(city.Content.Quests.Count(q => q.RequiredOperative == city.UnlockOperative), Is.EqualTo(1), $"{city.Id} needs one story for its operative");
    }

    [GdUnit4.TestCase]
    [GdUnit4.DataPoint(nameof(MissionCities))]
    public void MissionCitiesOpenOnlyAtTheirMission(WorldDefinition city)
    {
        Assert.That(city.UnlockOperative, Is.Null.Or.Empty, city.Id);
        Assert.That(CityRegistry.IsOpen(city, _ => true, city.UnlockAfterMission - 1), Is.False, city.Id);
        Assert.That(CityRegistry.IsOpen(city, _ => false, city.UnlockAfterMission), Is.True, city.Id);
        Assert.That(city.UnlockAfterMission, Is.EqualTo(LevelCatalog.Count), $"{city.Id} should open at the final mission");
    }

    /// <summary>Travelling carries the cleared-mission count into a city record and never lowers it.</summary>
    [GdUnit4.TestCase]
    public void TravelCarriesTheClearedMissionCountAndNeverLowersIt()
    {
        var rio = CityRegistry.ById("rio")!;
        var home = WorldSave.AfterMission(12);
        // First visit: a fresh record takes the count from the departing Los Angeles record.
        Assert.That(WorldStorage.TravelArrival(home, home, rio, null).Mission, Is.EqualTo(12));
        // An older city record (made when only 3 missions were done) is raised to 12.
        var old = WorldSave.ArrivalIn(rio, 3, OperativeRoster.Starter);
        Assert.That(WorldStorage.TravelArrival(home, home, rio, old).Mission, Is.EqualTo(12));
        // A record that already holds 12 is not lowered by a departure from a lower one.
        var cleared = WorldSave.ArrivalIn(rio, 12, OperativeRoster.Starter);
        var early = WorldSave.AfterMission(5);
        Assert.That(WorldStorage.TravelArrival(early, early, rio, cleared).Mission, Is.EqualTo(12));
    }

    /// <summary>Finishing Mission 11 does not open the late-game places; only finishing Mission 12 does.</summary>
    [GdUnit4.TestCase]
    public void SettlingMissionTwelveIsWhatOpensTheLateGamePlaces()
    {
        var rio = CityRegistry.ById("rio")!;
        Assert.That(CityRegistry.IsOpen(rio, _ => true, WorldSave.AfterMission(11).Mission), Is.False);
        Assert.That(CityRegistry.IsOpen(rio, _ => true, WorldSave.AfterMission(12).Mission), Is.True);
    }

    [GdUnit4.TestCase]
    [GdUnit4.DataPoint(nameof(OperativeCities))]
    public void OpensExactlyWhenItsOperativeIsRecruited(WorldDefinition city)
    {
        Assert.That(CityRegistry.IsOpen(city, name => name == city.UnlockOperative), Is.True, city.Id);
        Assert.That(CityRegistry.IsOpen(city, _ => false), Is.False, city.Id);
        Assert.That(OperativeRoster.RosterOrder, Does.Contain(city.UnlockOperative));
    }

    [GdUnit4.TestCase]
    [GdUnit4.DataPoint(nameof(Cities))]
    public void SaveRecordsAreValidAndUseTheirOwnRow(WorldDefinition city)
    {
        Assert.That(WorldSave.ArrivalIn(city, 3, OperativeRoster.Starter).Valid(), Is.True, city.Id);
        Assert.That(WorldStorage.StateKey(9, city), Is.EqualTo($"world:9:{city.Id}"));
        Assert.That(CityRegistry.ForIdentity(city.Identity), Is.SameAs(city));
    }

    [GdUnit4.TestCase]
    public void IdsAreUniqueAcrossEveryCity()
    {
        var quests = WorldContentCatalog.Quests.Concat(Cities.SelectMany(c => c.Content.Quests)).ToArray();
        Assert.That(quests.Select(q => q.Id), Is.Unique);
        Assert.That(quests.SelectMany(q => q.Objectives).Select(o => o.Id), Is.Unique);
        Assert.That(WorldContentCatalog.Residents.Concat(Cities.SelectMany(c => c.Content.Residents)).Select(r => r.Id), Is.Unique);
        Assert.That(WorldContentCatalog.Interiors.Concat(Cities.SelectMany(c => c.Content.Interiors)).Select(i => i.Id), Is.Unique);
        Assert.That(Cities.SelectMany(c => c.Content.Operations).Select(o => o.Id), Is.Unique);
        Assert.That(CityRegistry.All.Select(c => c.Id), Is.Unique);
    }

    [GdUnit4.TestCase]
    public void EachOperativeHasExactlyOneHomeCity() =>
        Assert.That(OperativeCities.Select(c => c.UnlockOperative), Is.EquivalentTo(OperativeRoster.RosterOrder));

    [GdUnit4.TestCase]
    public void SeaEdgesCoverTheStatedSideOnly()
    {
        Assert.That(MumbaiCity.Definition.Water(new WorldPoint(1000, 1000)), Is.True);
        Assert.That(MumbaiCity.Definition.Water(new WorldPoint(31000, 1000)), Is.False);
        Assert.That(HonoluluCity.Definition.Water(new WorldPoint(1000, 31000)), Is.True);
        Assert.That(DubaiCity.Definition.Water(new WorldPoint(9000, 1000)), Is.True);
    }
}
