using Godot;

namespace Wardline;

/// <summary>The level exit: unlocks the next mission, saves, then shows results or changes scene.</summary>
public partial class Finish : Area2D
{
    /// <summary>The scene after this level when it has no results overlay.</summary>
    [Export] public PackedScene TargetLevel { get; set; }

    /// <summary>This level's number, set in the editor.</summary>
    [Export] public int CurrentLevelNumber { get; set; } = 1;

    /// <summary>Scene-connected: a character reached the exit.</summary>
    public async void _on_body_entered(Node2D body)
    {
        if (body is not CharacterBody2D)
            return;
        GetNodeOrNull<AudioStreamPlayer>("../../AudioStreamPlayer")?.Stop();
        if (Global.Instance != null)
        {
            Global.Instance.ReachedFinish = true;
            Global.Instance.UnlockNextLevel(CurrentLevelNumber);
        }
        if (body is BaseCharacter character)
            character.StopMovement();
        GetNodeOrNull<AudioStreamPlayer>("FinishAudio")?.Play();

        Node scene = GetTree().CurrentScene;
        var score = scene.GetNodeOrNull<LevelScoreManager>("GameManager");
        score?.SaveScore(scene.Name);
        // The score was added by SaveScore above, so only the level moves here.
        if (SessionManager.Instance is { CurrentSessionId: > 0 } sessions)
            sessions.UpdateSession(sessions.CurrentSessionId, CurrentLevelNumber + 1, 0, 0);

        var scorecard = scene.GetNodeOrNull<CyberVictoryScorecard>("CyberVictoryScorecard");
        if (scorecard != null)
        {
            string title = "KAITO KUROGANE // CYBER SHOGUN";
            if (scene.FindChild("CyberShogun", true, false) is CyberShogun { ActiveProfile: { } profile })
                title = profile.CivilianName.ToUpperInvariant() + " // " + profile.DisplayName.ToUpperInvariant();
            scorecard.ShowScorecard(score?.Points ?? 0, 1, title);
            return;
        }

        await ToSignal(GetTree().CreateTimer(3.0), SceneTreeTimer.SignalName.Timeout);
        if (!IsInstanceValid(this) || !IsInsideTree())
            return;
        if (Global.Instance != null)
            Global.Instance.ReachedFinish = false;
        GetTree().ChangeSceneToPacked(TargetLevel);
    }
}
