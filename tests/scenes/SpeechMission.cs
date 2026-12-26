using System.Collections.Generic;
using Godot;

namespace Wardline;

/// <summary>A mission that builds nothing, records subtitles and can be told to hold speech.</summary>
public partial class SpeechMission : BareLevel
{
    /// <summary>Set by the test to hold the queue.</summary>
    public bool Suspended;

    /// <summary>The subtitles shown.</summary>
    public readonly List<string> Shown = new();

    /// <summary>Follows <see cref="Suspended"/>.</summary>
    public override bool SpeechSuspended => Suspended;

    /// <summary>Records instead of drawing.</summary>
    public override void ShowSpeechSubtitle(string text, float seconds) => Shown.Add(text);

    /// <summary>Skips the base class, which would build a whole level.</summary>
    public override void _Ready() { }
}
