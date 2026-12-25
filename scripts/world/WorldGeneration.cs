using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Wardline;

/// <summary>A generated footprint in local metres; Kind picks the modular asset.</summary>
public sealed record WorldProp(double X, double Y, double Width, double Depth, int Kind, bool Solid);

/// <summary>A chunk's payload: 256 terrain cells (0 ground, 1 route, 2 water, 3 outside) and props.</summary>
public sealed record WorldChunkData(Vector3I Address, byte[] Terrain, IReadOnlyList<WorldProp> Props);

/// <summary>
/// Pure, stable chunk generator, safe on a worker thread once the city's content is built. Shared
/// geography sampling keeps roads and water continuous across chunk seams.
/// </summary>
public static class WorldGeneration
{
    /// <summary>A fixed integer hash with unsigned 32-bit wrap-around.</summary>
    public static long HashCell(int x, int y, int layer)
    {
        uint n = unchecked((uint)x * 374761393u + (uint)y * 668265263u + (uint)layer * 2246822519u + 0x4e4b7631u);
        n = unchecked((n ^ (n >> 13)) * 1274126177u);
        return n ^ (n >> 16);
    }

    /// <summary>
    /// Builds one chunk of a city (Los Angeles when null). Protected places and trails get no solid props.
    /// </summary>
    public static WorldChunkData Generate(Vector3I address, WorldDefinition world = null)
    {
        world ??= WorldCatalog.Definition;
        var terrain = new byte[256];
        var props = new List<WorldProp>();
        for (int y = 0; y < 16; y++)
        {
            for (int x = 0; x < 16; x++)
            {
                var p = new WorldPoint(address.X * 128 + x * 8 + 4, address.Y * 128 + y * 8 + 4, address.Z);
                terrain[y * 16 + x] = (byte)(!world.InBounds(p) ? 3 : world.Water(p) ? 2 : world.Route(p) ? 1 : 0);
            }
        }
        for (int y = 0; y < 4; y++)
        {
            for (int x = 0; x < 4; x++)
            {
                long h = HashCell(address.X * 4 + x, address.Y * 4 + y, address.Z);
                long px = x * 32 + 9 + h % 5;
                long py = y * 32 + 9 + (h >> 4) % 5;
                var p = new WorldPoint(address.X * 128 + px, address.Y * 128 + py, address.Z);
                bool urban = world.Urban(p);
                if (!world.InBounds(p) || world.Water(p) || world.Route(p) || world.Arterial(p, 20.0))
                    continue;
                WorldPoint flat = p.WithLayer(0);
                if (world.Entrances.Any(e => e.Position.Distance(p) < 48.0) || world.Landmarks.Any(l => l.Position.Distance(p) < 24.0)
                    || world.Elevators.Any(e => e.Distance(flat) < 32.0) || world.ClearAreas.Any(c => c.Distance(p) < 32.0))
                    continue;
                int kind = address.Z > 0 ? 3 : world.PropKind(world.RegionAt(p).Id, urban, h);
                props.Add(new WorldProp(px, py, urban ? 12.0 : 5.0, urban ? 10.0 : 4.0, kind, true));
            }
        }
        return new WorldChunkData(address, terrain, props);
    }
}
