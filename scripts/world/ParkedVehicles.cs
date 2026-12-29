using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Wardline;

/// <summary>A car or motorbike standing at the roadside. Facing counts eighths of a turn from south.</summary>
public sealed record ParkedVehicle(string City, WorldPoint At, bool Car, int Paint, int Facing);

/// <summary>
/// The vehicles along the streets. Every street carries them, so a player never has to search for one. Where
/// they stand follows from the map; only the ones taken and left are remembered, and only until the game closes.
/// </summary>
public sealed class ParkedVehicles
{
    /// <summary>How close, in metres, a player must stand to take one.</summary>
    public const double Reach = 6.0;

    // The streets of a chunk run along 32 m from its west and north edges and are 16 m wide.
    private const double Street = 32, Kerb = 6;

    private readonly HashSet<ParkedVehicle> _taken = new();
    private readonly List<ParkedVehicle> _left = new();

    /// <summary>The vehicles standing in one chunk of a city.</summary>
    public IEnumerable<ParkedVehicle> In(WorldDefinition city, Vector3I chunk)
    {
        // Streets are at ground level, and a ship has none.
        if (chunk.Z != 0 || city.Id == "mothership")
            yield break;
        double west = chunk.X * 128.0, north = chunk.Y * 128.0;
        // The side streets, and any main road through the chunk that does not run along them.
        var streets = new List<(bool Upright, double Line)> { (true, Street), (false, Street) };
        foreach (bool upright in new[] { true, false })
        {
            double edge = upright ? west : north;
            double main = WorldDefinition.ArterialOffset
                + Math.Round((edge + 64 - WorldDefinition.ArterialOffset) / WorldDefinition.ArterialSpacing) * WorldDefinition.ArterialSpacing - edge;
            if (main >= 0 && main < 128 && main != Street)
                streets.Add((upright, main));
        }
        for (int i = 0; i < streets.Count * 2; i++)
        {
            // A car and a motorbike on each.
            var (upright, line) = streets[i / 2];
            bool car = i % 2 == 0;
            double along = car ? 66 : 110;
            var at = upright ? new WorldPoint(west + line + Kerb, north + along, 0) : new WorldPoint(west + along, north + line + Kerb, 0);
            var vehicle = new ParkedVehicle(city.Id, at, car, Math.Abs(chunk.X * 3 + chunk.Y * 5 + i) % 6, upright ? 0 : 2);
            if (!_taken.Contains(vehicle) && Fits(city, at))
                yield return vehicle;
        }
        foreach (ParkedVehicle vehicle in _left)
            if (vehicle.City == city.Id && Math.Floor(vehicle.At.X / 128) == chunk.X && Math.Floor(vehicle.At.Y / 128) == chunk.Y)
                yield return vehicle;
    }

    /// <summary>Open road, clear of water, the edge of the map and the buildings people walk into.</summary>
    private static bool Fits(WorldDefinition city, WorldPoint at) =>
        city.Playable(at) && !city.Water(at) && !VenueCatalog.In(city.Id).Any(venue =>
            Math.Abs(at.X - venue.Door.X) < VenueFacade.Cleared(venue.Kind).Half
            && at.Y > venue.Door.Y - VenueFacade.Cleared(venue.Kind).Depth && at.Y < venue.Door.Y + 2);

    /// <summary>The closest vehicle within reach, or null.</summary>
    public ParkedVehicle Near(WorldDefinition city, WorldPoint p)
    {
        var chunk = new Vector3I((int)Math.Floor(p.X / 128), (int)Math.Floor(p.Y / 128), p.Layer);
        return Enumerable.Range(-1, 3)
            .SelectMany(x => Enumerable.Range(-1, 3).SelectMany(y => In(city, chunk + new Vector3I(x, y, 0))))
            .Where(v => v.At.Distance(p) < Reach)
            .OrderBy(v => v.At.Distance(p))
            .FirstOrDefault();
    }

    /// <summary>Removes a vehicle from the roadside.</summary>
    public void Take(ParkedVehicle vehicle)
    {
        if (!_left.Remove(vehicle))
            _taken.Add(vehicle);
    }

    /// <summary>Stands a vehicle where its driver got out.</summary>
    public void Leave(ParkedVehicle vehicle) => _left.Add(vehicle);
}
