using Godot;

namespace Wardline;

/// <summary>Spawns the selected character with a follow camera, then removes itself.</summary>
public partial class CharacterSpawner : Node2D
{
    /// <summary>The spawned character.</summary>
    public CharacterBody2D Character { get; private set; }

    /// <summary>Spawns after the level has finished entering the tree.</summary>
    public override void _Ready() => Callable.From(SpawnCharacter).CallDeferred();

    /// <summary>Loads the scene for the selection, adds it to the level and frees the spawner.</summary>
    public void SpawnCharacter()
    {
        // All other characters use the main_character scene, which picks sprites from the selection.
        string path = Global.Instance?.SelectedCharacter == "Cyber Shogun"
            ? "res://scenes/gameplay/cyber_shogun.tscn" : "res://scenes/gameplay/main_character.tscn";
        Character = GD.Load<PackedScene>(path).Instantiate<CharacterBody2D>();
        Character.GlobalPosition = GlobalPosition;
        GetParent().AddChild(Character);
        Character.AddChild(new Camera2D
        {
            Enabled = true, Zoom = new Vector2(0.5f, 0.5f), PositionSmoothingEnabled = true, PositionSmoothingSpeed = 10.0f,
        });
        QueueFree();
    }
}
