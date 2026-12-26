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

/// <summary>Proves each compact city's authored data is reachable and consistent, and that cities can't disturb Los Angeles saves.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class KyotoCityTests
{
    private static WorldDefinition Kyoto => KyotoCity.Definition;
    private static IEnumerable<QuestDefinition> Quests => Kyoto.Content.Quests;

    /// <summary>A point is usable if it is on the map and not in the river.</summary>
    private static void AssertStandable(WorldPoint p, string what)
    {
        Assert.That(Kyoto.InBounds(p), Is.True, $"{what} out of bounds: {p}");
        Assert.That(Kyoto.Water(p), Is.False, $"{what} in water: {p}");
    }

    [GdUnit4.TestCase]
    public void GeographyIsCompactAndEveryDistrictIsPopulated()
    {
        Assert.That(Kyoto.Size, Is.EqualTo(32000));
        Assert.That(Kyoto.Regions.Select(r => r.Id), Is.EqualTo(new[] { 0, 1, 2, 3 }));
        Assert.That(Kyoto.Stations, Has.Count.EqualTo(16));
        foreach (var region in Kyoto.Regions)
        {
            Assert.That(Quests.Count(q => q.RegionId == region.Id), Is.EqualTo(2), region.Name);
            Assert.That(Kyoto.Content.Residents.Count(r => r.RegionId == region.Id), Is.EqualTo(2), region.Name);
            Assert.That(Kyoto.Landmarks.Count(l => Kyoto.RegionAt(l.Position).Id == region.Id), Is.EqualTo(2), region.Name);
        }
    }

    [GdUnit4.TestCase]
    public void EveryAuthoredPointIsStandableAndInItsOwnDistrict()
    {
        foreach (var s in Kyoto.Stations) { AssertStandable(s.Position, $"station {s.Id}"); Assert.That(Kyoto.Arterial(s.Position), Is.True); }
        foreach (var l in Kyoto.Landmarks) AssertStandable(l.Position, l.Name);
        AssertStandable(Kyoto.Skyport, "skyport");
        Assert.That(Kyoto.Arterial(Kyoto.Skyport), Is.True);
        foreach (var quest in Quests)
            foreach (var objective in quest.Objectives)
            {
                AssertStandable(objective.TargetLocation, objective.Id);
                Assert.That(Kyoto.RegionAt(objective.TargetLocation).Id, Is.EqualTo(quest.RegionId), objective.Id);
            }
        foreach (var r in Kyoto.Content.Residents)
        {
            AssertStandable(r.DayLocation, r.Id); AssertStandable(r.EveningLocation, r.Id);
            Assert.That(Kyoto.RegionAt(r.DayLocation).Id, Is.EqualTo(r.RegionId), r.Id);
        }
        foreach (var i in Kyoto.Content.Interiors) AssertStandable(i.EntranceLocation, i.Id);
        foreach (var o in Kyoto.Content.Operations) { AssertStandable(o.TerminalLocation, o.Id); Assert.That(Kyoto.RegionAt(o.TerminalLocation).Id, Is.EqualTo(o.RegionId), o.Id); }
    }

    [GdUnit4.TestCase]
    public void GeneratedPropsNeverCoverAuthoredPlaces()
    {
        foreach (var point in Kyoto.ClearAreas)
        {
            var chunk = WorldGeneration.Generate(point.Chunk(), Kyoto);
            foreach (var prop in chunk.Props)
                Assert.That(new WorldPoint(chunk.Address.X * 128 + prop.X, chunk.Address.Y * 128 + prop.Y).Distance(point), Is.GreaterThanOrEqualTo(32));
        }
    }

    [GdUnit4.TestCase]
    public void GenerationIsStableAndUsesOnlyKyotoArt()
    {
        var a = new ChunkAddress(100, 100);
        Assert.That(Kyoto.RegionAt(new WorldPoint(a.X * 128, a.Y * 128)).Id, Is.EqualTo(0));
        Assert.That(WorldGeneration.Generate(a, Kyoto).Terrain, Is.EqualTo(WorldGeneration.Generate(a, Kyoto).Terrain));
        for (int x = 20; x < 240; x += 20)
            for (int y = 20; y < 240; y += 20)
                Assert.That(WorldGeneration.Generate(new ChunkAddress(x, y), Kyoto).Props.Select(p => p.Kind), Is.All.InRange(0, 7));
    }

    [GdUnit4.TestCase]
    public void IdsAreUniqueAcrossAllCities()
    {
        var quests = WorldContentCatalog.Quests.Select(q => q.Id).Concat(Quests.Select(q => q.Id)).ToArray();
        var objectives = WorldContentCatalog.Quests.Concat(Quests).SelectMany(q => q.Objectives).Select(o => o.Id).ToArray();
        var residents = WorldContentCatalog.Residents.Select(r => r.Id).Concat(Kyoto.Content.Residents.Select(r => r.Id)).ToArray();
        var interiors = WorldContentCatalog.Interiors.Select(i => i.Id).Concat(Kyoto.Content.Interiors.Select(i => i.Id)).ToArray();
        Assert.That(quests, Is.Unique); Assert.That(objectives, Is.Unique); Assert.That(residents, Is.Unique); Assert.That(interiors, Is.Unique);
    }

    [GdUnit4.TestCase]
    public void EveryNonCombatStepHasWrittenLinesAndEveryQuestEndsInReachableOrder()
    {
        foreach (var quest in Quests)
        {
            if (!string.IsNullOrEmpty(quest.PrerequisiteQuestId)) Assert.That(Quests.Any(q => q.Id == quest.PrerequisiteQuestId), Is.True, quest.Id);
            foreach (var o in quest.Objectives.Where(o => o.Type != ObjectiveType.DefeatHostiles))
                Assert.That(WorldDialogueCatalog.HasAuthoredLines(o.Id), Is.True, o.Id);
        }
    }

    [GdUnit4.TestCase]
    public void AllQuestsCanBePlayedThroughInOrder()
    {
        var state = WorldSave.ArrivalIn(Kyoto, 1, OperativeRoster.Starter);
        var done = new HashSet<string>();
        for (int pass = 0; pass < 16 && done.Count < Quests.Count(); pass++)
            foreach (var quest in Quests.Where(q => !done.Contains(q.Id) && WorldQuestRules.IsAvailable(q, state, 2, _ => true)).ToArray())
            {
                state = state.WithQuestCompleted(quest.Id, quest.BranchChoices?.FirstOrDefault()?.ChoiceId);
                done.Add(quest.Id);
            }
        Assert.That(done, Has.Count.EqualTo(8));
        Assert.That(state.DistrictChoices[3].AsString(), Is.EqualTo("choice_kyoto_pumps"));
    }

    [GdUnit4.TestCase]
    public void KyotoQuestsOnlyAppearInKyoto()
    {
        var losAngeles = WorldSave.AfterMission(1);
        Assert.That(WorldQuestRules.Tracked(losAngeles, null, 3, _ => true)!.Quest.Id, Does.Not.StartWith("kq_"));
        Assert.That(WorldQuestRules.Tracked(WorldSave.ArrivalIn(Kyoto, 1, OperativeRoster.Starter), null, 3, _ => true)!.Quest.Id, Does.StartWith("kq_"));
    }

    [GdUnit4.TestCase]
    public void ResolvesIdentitiesWithoutConfusingKyotoAndTheOldLosAngelesName()
    {
        Assert.That(CityRegistry.ForIdentity("neo-kyoto-v1"), Is.SameAs(WorldCatalog.Definition));
        Assert.That(CityRegistry.ForIdentity("neo-los-angeles-v1"), Is.SameAs(WorldCatalog.Definition));
        Assert.That(CityRegistry.ForIdentity(Kyoto.Identity), Is.SameAs(Kyoto));
        Assert.That(CityRegistry.ForIdentity("unknown"), Is.Null);
    }

    [GdUnit4.TestCase]
    public void EachCityHasItsOwnSaveKeyAndLosAngelesKeepsTheOriginal()
    {
        Assert.That(WorldStorage.StateKey(7, null), Is.EqualTo("world:7"));
        Assert.That(WorldStorage.StateKey(7, WorldCatalog.Definition), Is.EqualTo("world:7"));
        Assert.That(WorldStorage.StateKey(7, Kyoto), Is.EqualTo("world:7:kyoto"));
    }

    [GdUnit4.TestCase]
    public void OldSaveRecordsWithoutCityFieldsStillLoad()
    {
        foreach (string identity in new[] { "neo-kyoto-v1", "neo-los-angeles-v1" })
        {
            var record = WorldSave.AfterMission(2).With(s => { s.World = identity; }).ToJsonDictionary();
            record.Remove("CurrentCity"); record.Remove("OperationClears");
            var loaded = WorldSave.FromJson(Godot.Json.ParseString(Godot.Json.Stringify(record)))!;
            Assert.That(loaded.Valid(), Is.True, identity);
            Assert.That(loaded.CurrentCity, Is.Empty);
        }
    }

    [GdUnit4.TestCase]
    public void KyotoPositionsAreRejectedOutsideKyotoBounds()
    {
        var state = WorldSave.ArrivalIn(Kyoto, 1, OperativeRoster.Starter);
        Assert.That(state.Valid(), Is.True);
        Assert.That((state.With(s => { s.Position = new WorldPoint(60000, 60000); })).Valid(), Is.False);
        Assert.That((state.With(s => { s.CurrentCity = "atlantis"; })).Valid(), Is.False);
    }

    [GdUnit4.TestCase]
    public void TravelKeepsEachCitysProgressSeparate()
    {
        var home = WorldSave.AfterMission(3).WithQuestCompleted("quest_ok_01", null);
        var visited = WorldSave.ArrivalIn(Kyoto, 3, OperativeRoster.Starter).WithQuestCompleted("kq_gion_01", null);

        var inKyoto = WorldStorage.TravelArrival(home, home, Kyoto, visited);
        Assert.That(inKyoto.World, Is.EqualTo(Kyoto.Identity));
        Assert.That(inKyoto.Position, Is.EqualTo(Kyoto.Skyport));
        Assert.That(inKyoto.CompletedQuests.Keys.Select(key => key.AsString()), Is.EquivalentTo(new[] { "kq_gion_01" }));

        var back = WorldStorage.TravelArrival(home.With(s => { s.CurrentCity = "kyoto"; }), inKyoto, WorldCatalog.Definition, null);
        Assert.That(back.World, Is.EqualTo(WorldCatalog.Identity));
        Assert.That(back.CurrentCity, Is.Empty);
        Assert.That(back.Position, Is.EqualTo(WorldCatalog.Definition.Skyport));
        Assert.That(back.CompletedQuests.Keys.Select(key => key.AsString()), Is.EquivalentTo(new[] { "quest_ok_01" }));
    }

    [GdUnit4.TestCase]
    public void FlyingKeepsTheDefeatReturnPointOfAnAlreadyVisitedCity()
    {
        var safehouse = new WorldPoint(44025, 76015);
        var home = WorldSave.AfterMission(3).With(s => { s.LastExtraction = safehouse; s.CurrentCity = "kyoto"; });
        var kyoto = WorldSave.ArrivalIn(Kyoto, 3, OperativeRoster.Starter);
        Assert.That(WorldStorage.TravelArrival(home, kyoto, WorldCatalog.Definition, null).LastExtraction, Is.EqualTo(safehouse));
        Assert.That(kyoto.LastExtraction, Is.EqualTo(Kyoto.Skyport), "A first arrival returns to the Skyport.");
    }

    [GdUnit4.TestCase]
    public void BothSkyportsAreOnRoadsAndClearOfMissionTerminals()
    {
        var la = WorldCatalog.Definition;
        Assert.That(la.Arterial(la.Skyport), Is.True);
        Assert.That(la.Water(la.Skyport), Is.False);
        Assert.That(la.NearbyEntrance(la.Skyport, 20), Is.Null);
        Assert.That(la.Content.Interiors.Min(i => i.EntranceLocation.Distance(la.Skyport)), Is.GreaterThan(14));
        Assert.That(la.Content.Residents.Min(r => r.DayLocation.Distance(la.Skyport)), Is.GreaterThan(14));
    }

    [GdUnit4.TestCase]
    public void OperationRewardsAreOneTimeThenBounded()
    {
        var operation = Kyoto.Content.Operations.Single();
        Assert.That(WorldTransactionService.OperationReward(operation, 0), Is.EqualTo((250, 0)));
        Assert.That(WorldTransactionService.OperationReward(operation, 1), Is.EqualTo((0, 60)));
        Assert.That(WorldTransactionService.OperationReward(operation, WorldTransactionService.MaxPaidRepeatClears), Is.EqualTo((0, 60)));
        Assert.That(WorldTransactionService.OperationReward(operation, WorldTransactionService.MaxPaidRepeatClears + 1), Is.EqualTo((0, 0)));
    }

    [GdUnit4.TestCase]
    public void KyotoHasNoCampaignMissions()
    {
        Assert.That(Kyoto.Entrances, Is.Empty);
        Assert.That(Kyoto.Elevators, Is.Empty);
        Assert.That(Kyoto.UnlockOperative, Is.EqualTo(OperativeRoster.Starter));
        Assert.That(Kyoto.InBounds(new WorldPoint(100, 100, 1)), Is.False);
    }
}
