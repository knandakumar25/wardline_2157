using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using Wardline;
using static Wardline.SaveStore;
using System.Text.Json;

/// <summary>Engine-independent geographic, deterministic-generation and bounded-streaming acceptance tests.</summary>
public class WorldTests
{
    /// <summary>The promised initial region is finite, north-up, fully named and has exactly the announced destinations.</summary>
    [GdUnit4.TestCase]
    public void GeographyAndDestinationsMatchTheWorldContract()
    {
        Assert.That((long)WorldCatalog.Size*WorldCatalog.Size/1000000,Is.EqualTo(16384));
        Assert.That(WorldCatalog.Regions.Count,Is.EqualTo(16));
        Assert.That(WorldCatalog.Landmarks.Count,Is.EqualTo(48));
        Assert.That(WorldCatalog.Landmarks.Select(l=>l.Name).Distinct().Count(),Is.EqualTo(48));
        Assert.That(WorldCatalog.Stations.Count,Is.EqualTo(256));
        Assert.That(WorldCatalog.Definition.RegionAt(new(1,1)).Name,Is.EqualTo("Angeles Crest Highlands"));
        Assert.That(WorldCatalog.Definition.RegionAt(new(127999,127999)).Name,Is.EqualTo("Ballona Reclamation Wetlands"));
        Assert.That(WorldCatalog.Entrances.Select(e=>WorldCatalog.Definition.RegionAt(e.Position).Id),Is.EqualTo(new[]{5,9,13,10,6,6,14,10,10,10,10,10}));
    }
    /// <summary>All transit and mission arrivals lie on connected arterials with no water/prop blockage within a foot radius.</summary>
    [GdUnit4.TestCase]
    public void ArrivalPositionsAreSafeAndNearTransit()
    {
        foreach(var station in WorldCatalog.Stations)
        {
            Assert.That(WorldCatalog.Definition.InBounds(station.Position)); Assert.That(WorldCatalog.Definition.Arterial(station.Position));
            Assert.That(WorldCatalog.Definition.Water(station.Position),Is.False);
        }
        foreach(var entrance in WorldCatalog.Entrances)
        {
            Assert.That(WorldCatalog.Definition.NearbyEntrance(entrance.Position)?.Mission,Is.EqualTo(entrance.Mission),"Closely spaced Spire terminals must select their own mission.");
            Assert.That(WorldCatalog.Definition.InBounds(entrance.Position),Is.True);
            Assert.That(WorldCatalog.Definition.NearestStation(entrance.Position).Position.Distance(entrance.Position with {Layer=0}),Is.LessThanOrEqualTo(64));
            var data=WorldGeneration.Generate(entrance.Position.Chunk());
            double x=entrance.Position.X%128,y=entrance.Position.Y%128;
            Assert.That(data.Props.Any(p=>Math.Abs(p.X-x)<p.Width/2+1 && Math.Abs(p.Y-y)<p.Depth/2+1),Is.False);
        }
        // Every row and column of the arterial grid is continuous, including bridge crossings.
        for(int i=0;i<16;i++) for(int step=0;step<1000;step++)
        {
            Assert.That(WorldCatalog.Definition.Route(new(4000+i*8000,step*128)),Is.True);
            Assert.That(WorldCatalog.Definition.Route(new(step*128,4000+i*8000)),Is.True);
        }
    }
    /// <summary>Generation does not depend on call order, process RNG or prior cache contents, and routes join at seams.</summary>
    [GdUnit4.TestCase]
    public void GenerationIsStableAcrossOrderAndSeams()
    {
        Assert.That(WorldGeneration.HashCell(1,2,0),Is.EqualTo(564085346L));
        foreach(var address in new[]{new ChunkAddress(0,0),new ChunkAddress(343,343),new ChunkAddress(999,999),new ChunkAddress(531,343,1)})
        {
            var first=WorldGeneration.Generate(address);
            WorldGeneration.Generate(new ChunkAddress(100,200));
            var second=WorldGeneration.Generate(address);
            Assert.That(second.Terrain,Is.EqualTo(first.Terrain)); Assert.That(second.Props,Is.EqualTo(first.Props));
            Assert.That(first.Props.All(p=>p.X-p.Width/2>=0 && p.X+p.Width/2<128 && p.Y-p.Depth/2>=0 && p.Y+p.Depth/2<128));
        }
        for(int c=0;c<1000;c+=17)
        {
            var left=WorldGeneration.Generate(new ChunkAddress(c,343)); var right=WorldGeneration.Generate(new ChunkAddress(c+1,343));
            // The y=32 local street crosses both outer cell columns identically.
            Assert.That(left.Terrain[4*16+15],Is.EqualTo(right.Terrain[4*16]));
        }
    }
    /// <summary>Large logical positions round-trip through bounded local coordinates, including future negative expansion.</summary>
    [GdUnit4.TestCase(127999.99,127999.99)] [GdUnit4.TestCase(-.25,-128.5)] [GdUnit4.TestCase(128,256)]
    public void ChunkCoordinatesRoundTrip(double x,double y)
    {
        var p=new WorldPoint(x,y); var chunk=p.Chunk();
        double localX=x-chunk.X*128,localY=y-chunk.Y*128;
        Assert.That(localX,Is.InRange(0,127.999999)); Assert.That(localY,Is.InRange(0,127.999999));
        Assert.That(chunk.X*128+localX,Is.EqualTo(x).Within(.0000001));
        Assert.That(chunk.Y*128+localY,Is.EqualTo(y).Within(.0000001));
    }
    /// <summary>A sweep with teleports and layer changes cannot grow the cache above 25 or active address set above nine.</summary>
    [GdUnit4.TestCase]
    public void StreamingCacheRemainsBoundedDuringSoak()
    {
        var stream=new WorldStream();
        for(int i=0;i<120;i++)
        {
            var center=new ChunkAddress(i*7%1000,i*13%1000,i%3);
            stream.Request(center);
            for(int wait=0;stream.Busy && wait<1000;wait++) { stream.Pump(center); Task.Delay(1); }
            Assert.That(stream.Busy,Is.False); Assert.That(stream.Cache.Count,Is.EqualTo(25));
            Assert.That(stream.Cache.Keys,Is.EquivalentTo(WorldStream.Window(center,2)));
            Assert.That(WorldStream.Window(center,1).Count(),Is.EqualTo(9));
        }
    }
    /// <summary>Snapshots and finale returns survive JSON; unknown versions and invalid layers are rejected.</summary>
    [GdUnit4.TestCase]
    public void SaveValidationAndFinaleRoutingAreVersioned()
    {
        for(int i=1;i<=12;i++)
        {
            var state=WorldSave.AfterMission(i,"Mirage Blade");
            Assert.That(state.Valid(),Is.True); Assert.That(state.Resume,Is.EqualTo("world"));
            Assert.That(JsonSerializer.Deserialize<WorldSave>(JsonSerializer.Serialize(state)),Is.EqualTo(state));
            Assert.That(WorldMissionRouting.LaunchPath(i),Does.EndWith(".tscn"));
        }
        Assert.That((WorldSave.AfterMission(1).With(s => { s.Version=2; })).Valid(),Is.False);
        Assert.That((WorldSave.AfterMission(1).With(s => { s.World="neo-kyoto-v1"; })).Valid(),Is.True);
        Assert.That((WorldSave.AfterMission(1).With(s => { s.World="invalid-world"; })).Valid(),Is.False);
        Assert.That((WorldSave.AfterMission(1).With(s => { s.Position=new(0,0,3); })).Valid(),Is.False);
        Assert.That(WorldMissionRouting.LaunchPath(5),Does.EndWith("act_ii_opening.tscn"));
        Assert.That(WorldMissionRouting.LaunchPath(8),Does.EndWith("act_ii_end_screen.tscn"));
    }
}

/// <summary>
/// World storage on an account save slot (2026-11-18), against <see cref="InMemorySaveStore"/>
/// (same commit rules as the server). Each test owns a fresh store, so nothing is shared.
/// </summary>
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
            Assert.That(state,Is.EqualTo(WorldSave.AfterMission(mission,"Oceanus")));
            var transit=state!.With(s => { s.Position=WorldCatalog.Stations[255].Position; s.Waypoint=new(1000,1000); s.Resume="mission"; s.Mission=mission; });
            WorldStorage.SaveRecord(id,transit,_store);
            CampaignSettlement.Save(id,mission,10,token,_store,"Oceanus");
            Assert.That(WorldStorage.LoadRecord(id,result.CurrentLevel,_store),Is.EqualTo(transit));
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
        Assert.That(WorldStorage.LoadRecord(first,5,_store),Is.EqualTo(WorldSave.AfterMission(4)));
        var state=WorldSave.AfterMission(3).With(s => { s.Position=WorldCatalog.Stations[0].Position; });
        WorldStorage.SaveRecord(first,state,_store);
        Assert.That(WorldStorage.LoadRecord(second,5,_store),Is.EqualTo(WorldSave.AfterMission(4)));
        Assert.That(WorldStorage.LoadRecord(first,5,_store),Is.EqualTo(state));
        _store.Offline=true;
        Assert.That(WorldStorage.SaveRecord(first,state.With(s => { s.Position=new(100,100); }),_store), Is.Not.Empty);
        _store.Offline=false;
        Assert.That(WorldStorage.LoadRecord(first,5,_store),Is.EqualTo(state));
    }

    /// <summary>A world document from a newer game version blocks settlement entirely and is never downgraded.</summary>
    [GdUnit4.TestCase]
    public void UnsupportedWorldVersionCannotPartiallySettleOrBeDowngraded()
    {
        int id=Campaign();
        var newer=JsonSerializer.Serialize(WorldSave.AfterMission(1).With(s => { s.Version=2; }));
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
