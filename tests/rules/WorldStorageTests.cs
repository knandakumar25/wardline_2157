using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using Wardline;
using static Wardline.SaveStore;
using System.Text.Json;

namespace AxiomForce.Tests;

/// <summary>
/// World storage on an account save slot (2026-11-18), against <see cref="InMemorySaveStore"/>
/// (same commit rules as the server). Each test owns a fresh store, so nothing is shared.
/// </summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class WorldStorageTests
{
    private InMemorySaveStore _store=null!;
    /// <summary>A fresh store per test.</summary>
    [GdUnit4.BeforeTest]
    public void Configure() { AccountDocs.Clear(); _store=new InMemorySaveStore(); }
    /// <summary>Creates a slot in this test's store.</summary>
    private int Campaign() => (_store.CreateSlot("world-fixture")).Id;

    /// <summary>Every mission commits its extraction alongside rewards; receipt replay cannot overwrite later free transit.</summary>
    [GdUnit4.TestCase]
    public void AllTwelveReturnsAreAtomicAndRetriesPreserveNewerWorldState()
    {
        int id=Campaign();
        for(int mission=1;mission<=12;mission++)
        {
            string token=Guid.NewGuid().ToString();
            var result=CampaignSettlement.Save(id,mission,10,token,_store,"Oceanus");
            Assert.That(result.Status,Is.EqualTo(CompletionSaveStatus.Saved));
            var state=WorldStorage.LoadRecord(id,result.CurrentLevel,_store);
            Assert.That(state!.ValueEquals(WorldSave.AfterMission(mission,"Oceanus")), Is.True);
            var transit=state!.With(s => { s.Position=WorldCatalog.Stations[255].Position; s.Waypoint=new(1000,1000); s.Resume="mission"; s.Mission=mission; });
            WorldStorage.SaveRecord(id,transit,_store);
            CampaignSettlement.Save(id,mission,10,token,_store,"Oceanus");
            Assert.That(WorldStorage.LoadRecord(id,result.CurrentLevel,_store)!.ValueEquals(transit), Is.True);
            // The next settlement preserves the waypoint, so clear it before comparing the next default arrival.
            WorldStorage.SaveRecord(id,transit.With(s => { s.Waypoint=null; }),_store);
        }
    }

    /// <summary>Campaigns without a record start after their last mission; independent campaigns never share positions; an outage changes nothing.</summary>
    [GdUnit4.TestCase]
    public void LegacyAndIndependentCampaignsRemainIsolated()
    {
        int first=Campaign(),second=Campaign();
        Assert.That(WorldStorage.LoadRecord(first,1,_store),Is.Null);
        Assert.That(WorldStorage.LoadRecord(first,5,_store)!.ValueEquals(WorldSave.AfterMission(4)), Is.True);
        var state=WorldSave.AfterMission(3).With(s => { s.Position=WorldCatalog.Stations[0].Position; });
        WorldStorage.SaveRecord(first,state,_store);
        Assert.That(WorldStorage.LoadRecord(second,5,_store)!.ValueEquals(WorldSave.AfterMission(4)), Is.True);
        Assert.That(WorldStorage.LoadRecord(first,5,_store)!.ValueEquals(state), Is.True);
        _store.Offline=true;
        Assert.That(WorldStorage.SaveRecord(first,state.With(s => { s.Position=new(100,100); }),_store), Is.Not.Empty);
        _store.Offline=false;
        Assert.That(WorldStorage.LoadRecord(first,5,_store)!.ValueEquals(state), Is.True);
    }

    /// <summary>A world document from a newer game version blocks settlement entirely and is never downgraded.</summary>
    [GdUnit4.TestCase]
    public void UnsupportedWorldVersionCannotPartiallySettleOrBeDowngraded()
    {
        int id=Campaign();
        var newer=Godot.Json.Stringify(WorldSave.AfterMission(1).With(s => { s.Version=2; }).ToJsonDictionary());
        _store.Commit(id,new SlotCommit(0) { Docs = [.. new[]{ new SlotDocWrite("world",newer,SchemaVersion:2) }] });
        string token=Guid.NewGuid().ToString();
        Assert.That((CampaignSettlement.Save(id,2,40,token,_store)).Status,Is.EqualTo(CompletionSaveStatus.Failed));
        Assert.That(WorldStorage.SaveRecord(id,WorldSave.AfterMission(2),_store), Is.Not.Empty);
        var slot=(_store.GetSlot(id))!;
        Assert.That(slot.Slot.CurrentLevel,Is.EqualTo(1));
        Assert.That(slot.Slot.TotalScore,Is.EqualTo(0));
        Assert.That(slot.Docs["world"].SchemaVersion,Is.EqualTo(2));
    }
}
