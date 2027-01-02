using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Wardline;

/// <summary>
/// The drones of the current quest encounter: spawning within budget, the melee arc, kill counting and
/// the alert level. Only quest objectives start encounters.
/// </summary>
public partial class WorldEncounterController : Node2D
{
    /// <summary>Raised once when a wave's kill target is met.</summary>
    [Signal] public delegate void WaveClearedEventHandler(string key);

    /// <summary>A wave resets this far from its centre.</summary>
    public const double LeashMetres = 70.0;

    // Reach must exceed where drones hold position, or one could hit a player who cannot hit back.
    private const double AttackReachMetres = 3.4, AttackHalfArcRadians = Math.PI / 4.0;

    private readonly List<WorldHostile> _live = new();
    private WorldPoint _center = new(0, 0);
    private int _required;

    /// <summary>The running wave's objective, or "".</summary>
    public string WaveKey { get; private set; } = "";

    /// <summary>Living drones.</summary>
    public int LiveCount => _live.Count;

    /// <summary>Drones destroyed this wave.</summary>
    public int Kills { get; private set; }

    /// <summary>The alert level from what the drones are doing.</summary>
    public AlertState Alert =>
        _live.Count == 0 ? AlertState.None
        : _live.Any(h => h.State == Awareness.Engaged) ? AlertState.Pursuit
        : _live.Any(h => h.State == Awareness.Investigating) ? AlertState.Search : AlertState.Suspicion;

    /// <summary>Starts a wave around a point; repeating the running one does nothing.</summary>
    public void StartWave(string key, WorldPoint center, int required)
    {
        if (WaveKey == key)
            return;
        Clear();
        WaveKey = key;
        _center = center;
        _required = required;
        Kills = 0;
        for (int i = 0; i < required; i++)
        {
            double angle = Math.Tau * i / required;
            TrySpawn(center.X + Math.Cos(angle) * 8.0, center.Y + Math.Sin(angle) * 8.0);
        }
    }

    /// <summary>Adds a drone if the budget allows.</summary>
    public bool TrySpawn(double x, double y)
    {
        if (!WorldPerformanceBudget.IsWithinBudget(0, _live.Count + 1, 0))
            return false;
        var hostile = new WorldHostile();
        hostile.Spawn(x, y);
        AddChild(hostile);
        _live.Add(hostile);
        return true;
    }

    /// <summary>Advances drones, ending the wave when the player leaves.</summary>
    public void Tick(double delta, WorldPoint player, Vector3I origin, Action<double> strike)
    {
        if (WaveKey.Length > 0 && _center.Distance(player) > LeashMetres)
        {
            Clear();
            return;
        }
        // A strike can defeat the player and clear the list, so loop a copy and stop then.
        foreach (WorldHostile hostile in _live.ToList())
        {
            if (!_live.Contains(hostile))
                break;
            hostile.Tick(delta, player, origin, strike);
        }
    }

    /// <summary>A melee swing, checked in metres; returns the drones hit.</summary>
    public int ResolveAttack(WorldPoint player, int facing, double damage)
    {
        double angle = facing * Math.PI / 4.0;
        double aimX = -Math.Sin(angle), aimY = Math.Cos(angle);
        int hits = 0;
        foreach (WorldHostile hostile in _live.ToList())
        {
            double dx = hostile.XMetres - player.X, dy = hostile.YMetres - player.Y;
            double distance = Math.Sqrt(dx * dx + dy * dy);
            if (distance > AttackReachMetres)
                continue;
            // Within a metre the direction flips with tiny moves, so it is always in the arc.
            if (distance > 1.0 && Math.Acos(Math.Clamp((dx * aimX + dy * aimY) / distance, -1.0, 1.0)) > AttackHalfArcRadians)
                continue;
            hits++;
            if (hostile.Hit(damage))
                Remove(hostile);
        }
        return hits;
    }

    /// <summary>A ground pound: hits every drone around the spot, whichever way the hero faces.</summary>
    public int ResolvePound(WorldPoint at, double damage)
    {
        int hits = 0;
        foreach (WorldHostile hostile in _live.ToList())
        {
            double dx = hostile.XMetres - at.X, dy = hostile.YMetres - at.Y;
            if (Math.Sqrt(dx * dx + dy * dy) > JumpArc.PoundRadius)
                continue;
            hits++;
            if (hostile.Hit(damage))
                Remove(hostile);
        }
        return hits;
    }

    /// <summary>Removes all drones and forgets the wave.</summary>
    public void Clear()
    {
        foreach (WorldHostile hostile in _live)
        {
            RemoveChild(hostile);
            hostile.QueueFree();
        }
        _live.Clear();
        WaveKey = "";
        Kills = 0;
        _required = 0;
    }

    /// <summary>Removes a destroyed drone and reports a finished wave.</summary>
    private void Remove(WorldHostile hostile)
    {
        _live.Remove(hostile);
        RemoveChild(hostile);
        hostile.QueueFree();
        Kills++;
        if (WaveKey.Length > 0 && Kills >= _required)
        {
            string key = WaveKey;
            Clear();
            EmitSignal(SignalName.WaveCleared, key);
        }
    }
}
