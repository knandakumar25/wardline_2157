using Godot;

namespace Wardline;

/// <summary>A pickup that plays its sound, then adds one point to the level score.</summary>
public partial class Collectable : Area2D
{
    private LevelScoreManager _score;
    private AudioStreamPlayer _sound;

    /// <summary>Finds the level score node and the pickup sound.</summary>
    public override void _Ready()
    {
        _score = GetNodeOrNull<LevelScoreManager>("%GameManager");
        _sound = GetNodeOrNull<AudioStreamPlayer>("CoinSound");
    }

    /// <summary>Scene-connected: a character collects it once the sound has had time to play.</summary>
    public async void _on_body_entered(Node2D body)
    {
        if (body is not CharacterBody2D)
            return;
        _sound?.Play();
        await ToSignal(GetTree().CreateTimer(0.2), SceneTreeTimer.SignalName.Timeout);
        if (!IsInstanceValid(this) || IsQueuedForDeletion())
            return;
        QueueFree();
        _score?.AddPoint();
    }
}
