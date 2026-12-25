using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Wardline;

/// <summary>
/// A bounded 5x5 prefetch window. At most one worker batch exists and stale results are dropped.
/// </summary>
public sealed class WorldStream
{
    private long _taskId = -1;
    private WorldChunkData[] _results = Array.Empty<WorldChunkData>();
    private Vector3I _requested;
    private readonly Dictionary<Vector3I, WorldChunkData> _cache = new();
    private readonly WorldDefinition _world;

    /// <summary>A stream of one city; changing city replaces the stream, so a late batch cannot land.</summary>
    public WorldStream(WorldDefinition world = null) => _world = world ?? WorldCatalog.Definition;

    /// <summary>The chunks held.</summary>
    public IReadOnlyDictionary<Vector3I, WorldChunkData> Cache => _cache;

    /// <summary>True while a batch runs or waits to be collected.</summary>
    public bool Busy => _taskId >= 0;

    /// <summary>Starts a batch for what is missing around a centre.</summary>
    public void Request(Vector3I center)
    {
        if (_taskId >= 0)
            return;
        _requested = center;
        var missing = Window(center, 2).Where(address => !_cache.ContainsKey(address)).ToArray();
        // Build lazy city content here, so workers only read it.
        _ = _world.Content;
        _ = _world.ClearAreas;
        WorldDefinition world = _world;
        var results = new WorldChunkData[missing.Length];
        _results = results;
        _taskId = WorkerThreadPool.AddTask(Callable.From(() =>
        {
            for (int i = 0; i < missing.Length; i++)
                results[i] = WorldGeneration.Generate(missing[i], world);
        }));
    }

    /// <summary>
    /// Takes a finished batch on the main thread and evicts outside the window. True when the batch was
    /// for this centre.
    /// </summary>
    public bool Pump(Vector3I center)
    {
        if (_taskId < 0 || !WorkerThreadPool.IsTaskCompleted(_taskId))
            return false;
        WorkerThreadPool.WaitForTaskCompletion(_taskId);
        _taskId = -1;
        var wanted = Window(center, 2).ToHashSet();
        foreach (Vector3I key in _cache.Keys.Where(key => !wanted.Contains(key)).ToList())
            _cache.Remove(key);
        foreach (WorldChunkData data in _results)
        {
            if (data != null && wanted.Contains(data.Address))
                _cache[data.Address] = data;
        }
        _results = Array.Empty<WorldChunkData>();
        return _requested == center;
    }

    /// <summary>A square ordered by distance (row-major between equals), so centre chunks apply first.</summary>
    public static List<Vector3I> Window(Vector3I center, int radius)
    {
        var offsets = from y in Enumerable.Range(-radius, 2 * radius + 1)
                      from x in Enumerable.Range(-radius, 2 * radius + 1)
                      select (x, y);
        // OrderBy is stable.
        return offsets.OrderBy(o => Math.Abs(o.x) + Math.Abs(o.y))
            .Select(o => new Vector3I(center.X + o.x, center.Y + o.y, center.Z)).ToList();
    }
}
