namespace Wardline;

/// <summary>What <see cref="MissionSpeechQueue"/> needs from the mission that owns it, 2D or 3D.</summary>
public interface ISpeechHost
{
    /// <summary>True while spoken lines must wait.</summary>
    bool SpeechSuspended { get; }

    /// <summary>Shows the subtitle of the line being spoken.</summary>
    void ShowSpeechSubtitle(string text, float seconds);
}
