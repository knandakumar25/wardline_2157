using System;
using System.Collections.Generic;

namespace Wardline;

/// <summary>
/// Everything the open-world systems need to know about one city. Read-only after setup. Content is
/// built on first use, so catalogs cannot deadlock during start-up.
/// </summary>
public sealed class WorldDefinition
{
    /// <summary>Spacing and offset of the arterial road grid shared by every city.</summary>
    public const int ArterialSpacing = 8000, ArterialOffset = 4000;

    private readonly Lazy<CityContent> _content;
    private readonly Lazy<IReadOnlyList<WorldPoint>> _clearAreas;

    /// <summary>Creates a definition; <paramref name="clearAreas"/> lists points kept free of props.</summary>
    public WorldDefinition(Func<CityContent> content, Func<CityContent, IReadOnlyList<WorldPoint>> clearAreas = null)
    {
        _content = new Lazy<CityContent>(content);
        _clearAreas = new Lazy<IReadOnlyList<WorldPoint>>(() => clearAreas?.Invoke(Content) ?? Array.Empty<WorldPoint>());
    }

    /// <summary>Stable short key stored in the save.</summary>
    public string Id { get; init; } = "";

    /// <summary>Versioned world identity written into this city's save record.</summary>
    public string Identity { get; init; } = "";

    /// <summary>English city name, translated at display time.</summary>
    public string DisplayName { get; init; } = "";

    /// <summary>English map heading.</summary>
    public string MapTitle { get; init; } = "";

    /// <summary>Width and height of the square surface, metres.</summary>
    public int Size { get; init; }

    /// <summary>Districts per side.</summary>
    public int RegionColumns { get; init; }

    /// <summary>Width of one district, metres.</summary>
    public int RegionSize { get; init; }

    /// <summary>Districts in north-up row-major order; each id equals its index.</summary>
    public IReadOnlyList<Region> Regions { get; init; } = Array.Empty<Region>();

    /// <summary>Free transit endpoints.</summary>
    public IReadOnlyList<Station> Stations { get; init; } = Array.Empty<Station>();

    /// <summary>Campaign mission terminals (Los Angeles only).</summary>
    public IReadOnlyList<Entrance> Entrances { get; init; } = Array.Empty<Entrance>();

    /// <summary>Named map destinations.</summary>
    public IReadOnlyList<Landmark> Landmarks { get; init; } = Array.Empty<Landmark>();

    /// <summary>Elevator positions; elevator N serves underground layer N+1.</summary>
    public IReadOnlyList<WorldPoint> Elevators { get; init; } = Array.Empty<WorldPoint>();

    /// <summary>English layer names, surface first.</summary>
    public IReadOnlyList<string> LayerNames { get; init; } = new[] { "Surface" };

    /// <summary>River centreline from north to south; empty means none.</summary>
    public IReadOnlyList<WorldPoint> River { get; init; } = Array.Empty<WorldPoint>();

    /// <summary>Half the river's width, metres.</summary>
    public double RiverHalfWidth { get; init; } = 180.0;

    /// <summary>Everything east of this X is sea; negative means no coast.</summary>
    public double CoastStartX { get; init; } = -1.0;

    /// <summary>Open sea along other map edges.</summary>
    public IReadOnlyList<SeaEdge> SeaEdges { get; init; } = Array.Empty<SeaEdge>();

    /// <summary>Lakes and reservoirs.</summary>
    public IReadOnlyList<LakeFootprint> Lakes { get; init; } = Array.Empty<LakeFootprint>();

    /// <summary>Y of the east-west railway; negative means none.</summary>
    public double RailY { get; init; } = -1.0;

    /// <summary>Districts built from dense architecture.</summary>
    public IReadOnlySet<int> UrbanRegionIds { get; init; } = new HashSet<int>();

    /// <summary>Art module for a generated prop: (region, urban, hash).</summary>
    public Func<int, bool, long, int> PropKind { get; init; }

    /// <summary>Folder of this city's module and landmark art, ending in a slash.</summary>
    public string ArtFolder { get; init; } = "";

    /// <summary>Where travellers arrive; on an arterial road.</summary>
    public WorldPoint Skyport { get; init; }

    /// <summary>Operative whose recruitment opens this city; "" means no gate.</summary>
    public string UnlockOperative { get; init; } = "";

    /// <summary>Mission that must be cleared before the city opens; 0 means no gate.</summary>
    public int UnlockAfterMission { get; init; }

    /// <summary>People, places and activities.</summary>
    public CityContent Content => _content.Value;

    /// <summary>Points where no solid prop may be generated.</summary>
    public IReadOnlyList<WorldPoint> ClearAreas => _clearAreas.Value;

    /// <summary>True when the city has an eastern coast.</summary>
    public bool HasCoast => CoastStartX >= 0.0;

    /// <summary>The containing district, clamped so the outer edge still has one.</summary>
    public Region RegionAt(WorldPoint p)
    {
        int row = Math.Clamp((int)(p.Y / RegionSize), 0, RegionColumns - 1);
        int column = Math.Clamp((int)(p.X / RegionSize), 0, RegionColumns - 1);
        return Regions[row * RegionColumns + column];
    }

    /// <summary>Nearest surface transit endpoint.</summary>
    public Station NearestStation(WorldPoint p)
    {
        WorldPoint flat = p.WithLayer(0);
        Station best = null;
        double bestDistance = double.PositiveInfinity;
        foreach (Station station in Stations)
        {
            double d = station.Position.Distance(flat);
            if (d < bestDistance)
                (bestDistance, best) = (d, station);
        }
        return best;
    }

    /// <summary>The closest mission terminal within reach, or null.</summary>
    public Entrance NearbyEntrance(WorldPoint p, double reach = 8.0)
    {
        Entrance best = null;
        double bestDistance = double.PositiveInfinity;
        foreach (Entrance entrance in Entrances)
        {
            double d = entrance.Position.Distance(p);
            if (d < reach && d < bestDistance)
                (bestDistance, best) = (d, entrance);
        }
        return best;
    }

    /// <summary>The shared main road lattice.</summary>
    public bool Arterial(WorldPoint p, double halfWidth = 8.0) =>
        GridDistance(p.X, ArterialSpacing, ArterialOffset) < halfWidth || GridDistance(p.Y, ArterialSpacing, ArterialOffset) < halfWidth;

    /// <summary>Local streets and arterials.</summary>
    public bool Route(WorldPoint p) => Arterial(p) || GridDistance(p.X, 128, 32) < 5.0 || GridDistance(p.Y, 128, 32) < 5.0;

    /// <summary>Finite surface bounds, plus one 2 km square per underground network.</summary>
    public bool InBounds(WorldPoint p)
    {
        if (!double.IsFinite(p.X) || !double.IsFinite(p.Y))
            return false;
        if (p.Layer == 0)
            return p.X >= 0.0 && p.Y >= 0.0 && p.X < Size && p.Y < Size;
        if (p.Layer < 1 || p.Layer > Elevators.Count)
            return false;
        WorldPoint elevator = Elevators[p.Layer - 1];
        return Math.Abs(p.X - elevator.X) < 1024.0 && Math.Abs(p.Y - elevator.Y) < 1024.0;
    }

    /// <summary>
    /// The west/north and east/south limits, metres, of the square of the surface the player can reach.
    /// Unset (0, 0) means the whole surface.
    /// </summary>
    public int PlayMin { get; init; }

    /// <summary>See <see cref="PlayMin"/>.</summary>
    public int PlayMax { get; init; }

    /// <summary>The width of the reachable surface, metres.</summary>
    public int PlaySize => PlayMax > PlayMin ? PlayMax - PlayMin : Size;

    /// <summary>
    /// In bounds and, on the surface, inside the reachable square. Saves are still checked against
    /// <see cref="InBounds"/>, so a record made before the limit stays readable.
    /// </summary>
    public bool Playable(WorldPoint p) =>
        InBounds(p) && (p.Layer != 0 || PlayMax <= PlayMin
            || (p.X >= PlayMin && p.Y >= PlayMin && p.X < PlayMax && p.Y < PlayMax));

    /// <summary>Water is physical except where a route crosses it as a bridge.</summary>
    public bool Water(WorldPoint p)
    {
        if (p.Layer != 0 || Route(p))
            return false;
        if (River.Count > 0)
        {
            double riverX = River[^1].X;
            for (int i = 1; i < River.Count; i++)
            {
                if (p.Y > River[i].Y)
                    continue;
                double t = (p.Y - River[i - 1].Y) / (River[i].Y - River[i - 1].Y);
                riverX = River[i - 1].X + (River[i].X - River[i - 1].X) * t;
                break;
            }
            if (Math.Abs(p.X - riverX) < RiverHalfWidth)
                return true;
        }
        if (HasCoast && p.X > CoastStartX)
            return true;
        foreach (SeaEdge edge in SeaEdges)
        {
            bool inSea = edge.Side switch
            {
                SeaSide.North => p.Y < edge.Depth,
                SeaSide.South => p.Y > Size - edge.Depth,
                SeaSide.West => p.X < edge.Depth,
                _ => p.X > Size - edge.Depth,
            };
            if (inSea)
                return true;
        }
        int region = RegionAt(p).Id;
        foreach (LakeFootprint lake in Lakes)
        {
            if (lake.RegionId == region && Math.Pow((p.X - lake.CenterX) / lake.RadiusX, 2.0)
                    + Math.Pow((p.Y - lake.CenterY) / lake.RadiusY, 2.0) < 1.0)
                return true;
        }
        return false;
    }

    /// <summary>Dense architecture, as opposed to natural scatter.</summary>
    public bool Urban(WorldPoint p) => p.Layer > 0 || UrbanRegionIds.Contains(RegionAt(p).Id);

    /// <summary>Distance to a periodic line, continuous across chunk seams.</summary>
    private static double GridDistance(double value, double spacing, double offset)
    {
        double r = Godot.Mathf.PosMod(value - offset, spacing);
        return Math.Min(r, spacing - r);
    }
}
