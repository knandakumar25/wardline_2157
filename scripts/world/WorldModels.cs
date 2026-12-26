using System;
using System.Collections.Generic;
using Godot;

namespace Wardline;

// Read-only data records of the open world: coordinates, districts, map features, quests and authored content.

/// <summary>
/// Stable metre coordinates (double precision X/Y plus a layer: 0 surface, 1+ underground). The
/// JSON layout is {"X":..,"Y":..,"Layer":..}. Equality compares all three.
/// </summary>
public sealed record WorldPoint(double X, double Y, int Layer = 0)
{
    /// <summary>The containing 128 m chunk (x, y, layer), floored so negatives work.</summary>
    public Vector3I Chunk() => new((int)Math.Floor(X / 128.0), (int)Math.Floor(Y / 128.0), Layer);

    /// <summary>Distance on one layer; points on different layers are never adjacent.</summary>
    public double Distance(WorldPoint other) =>
        Layer != other.Layer ? double.PositiveInfinity : Math.Sqrt((X - other.X) * (X - other.X) + (Y - other.Y) * (Y - other.Y));

    /// <summary>A copy with a different X.</summary>
    public WorldPoint WithX(double value) => this with { X = value };

    /// <summary>A copy with a different layer.</summary>
    public WorldPoint WithLayer(int value) => this with { Layer = value };

    /// <summary>The save-file form.</summary>
    public Godot.Collections.Dictionary ToDictionary() => new() { { "X", X }, { "Y", Y }, { "Layer", Layer } };

    /// <summary>Reads the save-file form; null when the data is not a point.</summary>
    public static WorldPoint FromVariant(Variant data)
    {
        if (data.VariantType != Variant.Type.Dictionary)
            return null;
        var d = data.AsGodotDictionary();
        if (!d.ContainsKey("X") || !d.ContainsKey("Y"))
            return null;
        return new WorldPoint(d["X"].AsDouble(), d["Y"].AsDouble(), d.TryGetValue("Layer", out Variant layer) ? layer.AsInt32() : 0);
    }
}

/// <summary>Which map edge a stretch of sea runs along.</summary>
public enum SeaSide { North, South, West, East }

/// <summary>A district's identity and terrain family, in north-up row-major order.</summary>
public sealed record Region(int Id, string Name, string Biome);

/// <summary>A permanently visible destination; kind is plaza, architecture or scenic.</summary>
public sealed record Landmark(int Id, string Name, string Kind, WorldPoint Position);

/// <summary>A free surface transit endpoint.</summary>
public sealed record Station(int Id, WorldPoint Position);

/// <summary>A story-gated mission terminal beside its transit endpoint.</summary>
public sealed record Entrance(int Mission, WorldPoint Position);

/// <summary>Open sea along one map edge, reaching <paramref name="Depth"/> metres inland.</summary>
public sealed record SeaEdge(SeaSide Side, double Depth);

/// <summary>An ellipse of open water inside one region; radii in metres.</summary>
public sealed record LakeFootprint(int RegionId, double CenterX, double CenterY, double RadiusX, double RadiusY);

/// <summary>One written conversation: who speaks and the lines in order.</summary>
public sealed record Conversation(string Speaker, IReadOnlyList<string> Lines);

/// <summary>
/// The people, places and activities of one city. Quest, resident, interior and operation ids are
/// unique across all cities, because saves store only the id.
/// </summary>
public sealed record CityContent(
    IReadOnlyList<QuestDefinition> Quests,
    IReadOnlyList<NamedResident> Residents,
    IReadOnlyList<InteriorDefinition> Interiors,
    IReadOnlySet<string> ListedSafehouseIds,
    IReadOnlyList<SideOperationDefinition> Operations,
    IReadOnlyDictionary<string, Conversation> Conversations = null);
