using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>The walk-in buildings: clear doors, reachable insides, and going in and out.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class VenueTests
{
    /// <summary>Frees the world.</summary>
    [GdUnit4.AfterTest]
    public void After() => Cleanup();

    /// <summary>All ten kinds stand in all ten cities, with ids of their own and doors the player can reach.</summary>
    [GdUnit4.TestCase]
    public void EveryCityHasAllTen()
    {
        foreach (string id in new[] { "los-angeles", "kyoto", "mumbai", "honolulu", "dubai", "luanda", "beirut", "rio", "reykjavik", "sydney" })
        {
            WorldDefinition city = CityRegistry.ById(id);
            Venue[] venues = VenueCatalog.In(id).ToArray();
            Assert.That(venues.Select(v => v.Kind), Is.EquivalentTo(System.Enum.GetValues<VenueKind>()), id);
            Assert.That(venues.All(v => city.Playable(v.Door)), id);
            Assert.That(venues.All(v => venues.All(other => other == v || other.Door.Distance(v.Door) > 50)), id);
        }
        Assert.That(VenueCatalog.All.Select(v => v.Id), Is.Unique);
    }

    /// <summary>Every door is on dry ground and far enough from other things to be used.</summary>
    [GdUnit4.TestCase]
    public void DoorsAreClear()
    {
        foreach (Venue venue in VenueCatalog.All)
        {
            WorldDefinition city = CityRegistry.ById(venue.CityId);
            Assert.That(city.Water(venue.Door), Is.False, venue.Id);
            Assert.That(city.Content.Interiors.All(i => i.EntranceLocation.Distance(venue.Door) > 16), venue.Id);
            Assert.That(city.Content.Residents.All(r => r.DayLocation.Distance(venue.Door) > 16 && r.EveningLocation.Distance(venue.Door) > 16), venue.Id);
            Assert.That(city.Landmarks.All(l => l.Position.Distance(venue.Door) > 30), venue.Id);
            Assert.That(city.Entrances.All(e => e.Position.Distance(venue.Door) > 16), venue.Id);
            Assert.That(city.NearestStation(venue.Door).Position.Distance(venue.Door), Is.GreaterThan(16), venue.Id);
        }
    }

    /// <summary>Every person, exhibit, hidden item and the door can be walked to from the entrance.</summary>
    [GdUnit4.TestCase]
    public void EverySpotCanBeReached()
    {
        foreach (Venue venue in VenueCatalog.All)
        {
            var inside = Add(new VenueInterior { Venue = venue });
            const float step = 0.25f;
            var seen = new HashSet<Vector2I>();
            var queue = new Queue<Vector2I>();
            var start = (Vector2I)(venue.Entry / step).Round();
            Assert.That(inside.CanStand((Vector2)start * step), venue.Id);
            queue.Enqueue(start);
            seen.Add(start);
            while (queue.Count > 0)
            {
                Vector2I at = queue.Dequeue();
                foreach (var next in new[] { at + Vector2I.Up, at + Vector2I.Down, at + Vector2I.Left, at + Vector2I.Right })
                {
                    if (!seen.Contains(next) && inside.CanStand((Vector2)next * step))
                    {
                        seen.Add(next);
                        queue.Enqueue(next);
                    }
                }
            }
            var spots = venue.Spots.Select(spot => (spot.Name, spot.At)).Append(("door", new Vector2(0, venue.Room.Y / 2)));
            foreach (var (name, target) in spots)
            {
                bool usable = seen.Any(cell =>
                {
                    inside.PlaceAt((Vector2)cell * step);
                    VenueSpot near = inside.Nearest();
                    return near != null && near.At == target;
                });
                Assert.That(usable, $"{venue.Id}: {name}");
            }
        }
    }

    /// <summary>Going in records the visit, finding records the item, and the door leads back out.</summary>
    [GdUnit4.TestCase]
    public async Task VisitAndLeave()
    {
        NeoKyotoWorld world = Add(new NeoKyotoWorld());
        await Frames(120);
        Venue museum = VenueCatalog.In("los-angeles").First();
        world.PreviewPlace(museum.Door.X, museum.Door.Y);
        await Frames(5);
        world.EnterVenue(museum);
        Assert.That(world.Interior, Is.Not.Null);
        Assert.That(world.State.VisitedVenues.ContainsKey(museum.Id));

        world.Interior.PlaceAt(museum.Spots.Single(spot => spot.Kind == SpotKind.Find).At);
        world.UseSpot();
        Assert.That(world.State.VenueFinds.ContainsKey(museum.Id));
        WorldSave copy = WorldSave.FromJson(world.State.ToJsonDictionary());
        Assert.That(copy.VenueFinds.ContainsKey(museum.Id));
        Assert.That(copy.VisitedVenues.ContainsKey(museum.Id));

        world.Interior.PlaceAt(museum.Entry);
        await Frames(2);
        Assert.That(world.Interior.Nearest().Kind, Is.EqualTo(SpotKind.Exit));
        world.UseSpot();
        Assert.That(world.Interior, Is.Null);
        Assert.That(world.PositionMetres.Distance(museum.Door), Is.LessThan(8.0));
    }

    /// <summary>On the map, the pointer over a building names it and choosing it sets the waypoint there.</summary>
    [GdUnit4.TestCase]
    public async Task PointAndChooseOnTheMap()
    {
        NeoKyotoWorld world = Add(new NeoKyotoWorld());
        await Frames(120);
        world._UnhandledInput(new InputEventAction { Action = "world_map", Pressed = true });
        await Frames(3);
        var map = (WorldMap)world.FindChild("WorldMapViewport", true, false);
        Assert.That(map.HasFocus());
        // The map open here is Los Angeles's.
        Venue[] here = VenueCatalog.In("los-angeles").ToArray();
        foreach (Venue venue in here)
        {
            map.PointAt(venue.Door);
            Assert.That(map.Hovered?.Position, Is.EqualTo(venue.Door), venue.Id);
        }
        map.Choose();
        await Frames(3);
        Assert.That(world.State.Waypoint, Is.EqualTo(here[^1].Door));
        Vector2 before = map.Cursor;
        map.MovePointer(new Vector2(50, 0));
        Assert.That(map.Cursor.X, Is.EqualTo(before.X + 50).Within(0.01));
    }

    /// <summary>The street arrow shows for a distant waypoint and goes on arrival and indoors.</summary>
    [GdUnit4.TestCase]
    public async Task ArrowPointsToTheWaypoint()
    {
        NeoKyotoWorld world = Add(new NeoKyotoWorld());
        await Frames(120);
        var arrow = (WaypointArrow)world.FindChild("WaypointArrow", true, false);
        Assert.That(arrow.Pointing, Is.False);
        Venue museum = VenueCatalog.In("los-angeles").First();
        world.SetWaypoint(museum.Door);
        await Frames(3);
        Assert.That(arrow.Pointing);
        world.PreviewPlace(museum.Door.X, museum.Door.Y);
        await Frames(3);
        Assert.That(arrow.Pointing, Is.False);
    }
}
