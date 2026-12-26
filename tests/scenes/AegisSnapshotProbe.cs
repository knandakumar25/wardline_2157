using Godot;

namespace Wardline;

/// <summary>
/// A <see cref="ShatteredAegisMission"/> that hides the HUD, pauses the music and mixes process modes before the arrival
/// film takes its snapshot, so restoring can be told apart from enabling everything.
/// </summary>
public partial class AegisSnapshotProbe : ShatteredAegisMission
{
    /// <summary>Seeds the unusual states, then continues as usual.</summary>
    protected override void OnLevelReady()
    {
        GetNode<CanvasLayer>("MissionHUD").Visible = false;
        GetNode<AudioStreamPlayer>("AudioStreamPlayer").StreamPaused = true;
        var always = new Node { Name = "ExplicitAlways", ProcessMode = ProcessModeEnum.Always };
        always.AddChild(new Node { Name = "ExplicitDisabled", ProcessMode = ProcessModeEnum.Disabled });
        AddChild(always);
        AddChild(new Node { Name = "ExplicitPausable", ProcessMode = ProcessModeEnum.Pausable });
        base.OnLevelReady();
    }
}
