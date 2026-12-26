using System.Linq;
using Godot;

namespace Wardline;

/// <summary>
/// Resources for the operative and enemy animations in assets/characters/rendered. A missing file
/// gives null or an invisible placeholder, so a character leaves a gap instead of logging errors.
/// </summary>
public static class OperativeVisuals
{
    /// <summary>Every animation name actors play; the placeholder defines all of them.</summary>
    public static readonly string[] AnimationNames = { "default", "idle", "running", "jumping", "falling", "double_jump", "hit",
        "blade_dash", "sword_attack", "karate_attack", "finished" };

    /// <summary>Animations that play once, so waits on animation_finished are released.</summary>
    public static readonly string[] OneShot = { "blade_dash", "sword_attack", "karate_attack", "hit" };

    private static SpriteFrames _placeholder;

    /// <summary>Path of an operative's animation resource.</summary>
    public static string ResourcePath(string operativeName) =>
        $"res://assets/characters/rendered/{OperativeRegistry.GetProfile(operativeName).Id}.tres";

    /// <summary>Path of an operative's selection portrait.</summary>
    public static string PortraitPath(string operativeName) =>
        $"res://assets/characters/rendered/{OperativeRegistry.GetProfile(operativeName).Id}_portrait.png";

    /// <summary>An operative's animations, or the placeholder.</summary>
    public static SpriteFrames LoadFrames(string operativeName) => LoadFramesAt(ResourcePath(operativeName));

    /// <summary>Animations by path, or the placeholder.</summary>
    public static SpriteFrames LoadFramesAt(string path) => TryLoadAt(path) ?? Placeholder;

    /// <summary>An operative's animations, or null.</summary>
    public static SpriteFrames TryLoadFrames(string operativeName) => TryLoadAt(ResourcePath(operativeName));

    /// <summary>One empty frame per animation, so collision and scripts keep working.</summary>
    public static SpriteFrames Placeholder
    {
        get
        {
            if (_placeholder != null)
                return _placeholder;
            var frames = new SpriteFrames();
            foreach (string name in AnimationNames)
            {
                if (!frames.HasAnimation(name))
                    frames.AddAnimation(name);
                frames.SetAnimationLoopMode(name, OneShot.Contains(name) ? SpriteFrames.LoopMode.None : SpriteFrames.LoopMode.Linear);
                frames.AddFrame(name, null);
            }
            return _placeholder = frames;
        }
    }

    /// <summary>The resource if the file exists.</summary>
    private static SpriteFrames TryLoadAt(string path) => ResourceLoader.Exists(path) ? GD.Load<SpriteFrames>(path) : null;
}
