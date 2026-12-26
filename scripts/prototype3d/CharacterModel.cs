using Godot;

namespace Wardline;

/// <summary>Loads a Kenney Mini Character at human height.</summary>
public static class CharacterModel
{
    /// <summary>The models are 0.67 units tall; this makes them about 1.8 metres.</summary>
    private const float Scale = 2.7f;

    /// <summary>Adds the named character under a node and returns its animation player, loops set.</summary>
    public static AnimationPlayer Add(Node3D parent, string name)
    {
        var model = GD.Load<PackedScene>($"res://assets/3d/kenney/mini_characters/{name}.glb").Instantiate<Node3D>();
        model.Scale = Vector3.One * Scale;
        parent.AddChild(model);
        var animation = (AnimationPlayer)model.FindChildren("*", nameof(AnimationPlayer), true, false)[0];
        foreach (string loop in new[] { "idle", "walk", "sprint" })
            animation.GetAnimation(loop).LoopMode = Animation.LoopModeEnum.Linear;
        return animation;
    }
}
