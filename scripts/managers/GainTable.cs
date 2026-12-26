using System;
using System.Collections.Generic;
using Godot;
using FileAccess = Godot.FileAccess;

namespace Wardline;

/// <summary>
/// A generated table of per-file playback gains: {"files": {"res://path": {"gain_db": g}}}, used for
/// voice lines and mission music. Files are never re-encoded; players add the gain to their volume.
/// A missing table or entry gives 0 dB.
/// </summary>
public sealed class GainTable
{
    /// <summary>Upper bound on any gain magnitude; same value as MAX_GAIN_DB in the generators.</summary>
    public const float MaxGainDb = 30.0f;

    private readonly string _path;
    private readonly float _limit;
    private Dictionary<string, float> _gains;

    /// <summary>Creates a lazily loaded table for a res:// JSON file, clamping gains to +/- <paramref name="limit"/>.</summary>
    public GainTable(string path = "", float limit = MaxGainDb)
    {
        _path = path;
        _limit = limit;
    }

    /// <summary>Parses table JSON into resource path to gain in dB; wrong shapes and invalid JSON give no entry.</summary>
    public static Dictionary<string, float> Parse(string json, float limit = MaxGainDb)
    {
        var result = new Dictionary<string, float>();
        var parser = new Json();
        if (parser.Parse(json) != Error.Ok || parser.Data.VariantType != Variant.Type.Dictionary)
            return result;
        var root = parser.Data.AsGodotDictionary();
        if (!root.TryGetValue("files", out Variant files) || files.VariantType != Variant.Type.Dictionary)
            return result;
        foreach (var (path, entry) in files.AsGodotDictionary())
        {
            // Godot's JSON parser yields floats for every number, including whole ones.
            if (entry.VariantType == Variant.Type.Dictionary && entry.AsGodotDictionary().TryGetValue("gain_db", out Variant gain)
                && gain.VariantType == Variant.Type.Float)
                result[path.AsString()] = Math.Clamp(gain.AsSingle(), -limit, limit);
        }
        return result;
    }

    /// <summary>Gain in dB for a resource path (already clamped); 0 when absent.</summary>
    public float GainDb(string resPath) => (_gains ??= Load()).GetValueOrDefault(resPath, 0.0f);

    /// <summary>Whether the table has an entry for <paramref name="resPath"/>.</summary>
    public bool Contains(string resPath) => (_gains ??= Load()).ContainsKey(resPath);

    /// <summary>Loads the table once. A file that does not parse is reported so a broken generator is noticed.</summary>
    private Dictionary<string, float> Load()
    {
        if (!FileAccess.FileExists(_path))
            return new Dictionary<string, float>();
        string text = FileAccess.GetFileAsString(_path);
        Dictionary<string, float> table = Parse(text, _limit);
        if (table.Count == 0 && new Json().Parse(text) != Error.Ok)
            GD.PushWarning($"GainTable: ignoring unreadable {_path}");
        return table;
    }
}
