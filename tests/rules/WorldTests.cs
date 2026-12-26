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

/// <summary>Engine-independent geographic, deterministic-generation and bounded-streaming acceptance tests.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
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
            for(int wait=0;stream.Busy && wait<1000;wait++) { stream.Pump(center); System.Threading.Thread.Sleep(1); }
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
            Assert.That(WorldSave.FromJson(Godot.Json.ParseString(Godot.Json.Stringify(state.ToJsonDictionary())))!.ValueEquals(state),Is.True);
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
