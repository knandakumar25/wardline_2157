using System.Collections.Generic;

namespace Wardline;

/// <summary>A Shattered Aegis mission that only records what the boss controller asks of it.</summary>
public partial class FortressMission : ShatteredAegisMission
{
    /// <summary>The story beats asked for.</summary>
    public readonly List<string> Beats = new();

    /// <summary>The shield pylons the controller placed.</summary>
    public readonly List<AegisDevice> Devices = new();

    /// <summary>Records the beat.</summary>
    public override void QueueBeat(string id) => Beats.Add(id);

    /// <summary>Records and parents the pylon.</summary>
    public override void AddArenaDevice(AegisDevice device)
    {
        Devices.Add(device);
        AddChild(device);
    }

    /// <summary>Skips the base class, which would build the whole mission.</summary>
    public override void _Ready() { }
}
