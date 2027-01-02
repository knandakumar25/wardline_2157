using System.Collections.Generic;
using Godot;

namespace Wardline;

/// <summary>Where a touch button sits: the arc at the bottom right, or the row above it.</summary>
public enum TouchZone { Arc, TopRow }

/// <summary>One button: the InputMap action it presses, its translation key and zone.</summary>
public sealed record ButtonSpec(string Action, string Label, TouchZone Zone = TouchZone.Arc);

/// <summary>
/// The on-screen controls of one play mode: the joystick actions ("" for unused directions) and the
/// buttons. Every action is an existing InputMap action.
/// </summary>
public sealed record TouchLayout(string Name, string Left, string Right, string Up, string Down, IReadOnlyList<ButtonSpec> Buttons)
{
    /// <summary>Missions: the stick only moves sideways, so a drifting thumb cannot jump.</summary>
    public static TouchLayout Platformer() => new("platformer", "left", "right", "", "", new ButtonSpec[]
    {
        new("jump", "Jump"), new("attack", "Attack"), new("karate", "Ability"), new("dash", "Dash"),
        new("escape", "Pause", TouchZone.TopRow), new("squad_next", "Squad", TouchZone.TopRow),
    });

    /// <summary>The top-down mission.</summary>
    public static TouchLayout Isometric() => new("isometric", "iso_move_left", "iso_move_right", "iso_move_up", "iso_move_down", new ButtonSpec[]
    {
        new("iso_primary_attack", "Attack"), new("iso_special_ability", "Ability"), new("iso_dash", "Dash"),
        new("iso_interact", "Use"), new("iso_pause", "Pause", TouchZone.TopRow),
    });

    /// <summary>The open world. Guard and Run are held.</summary>
    public static TouchLayout World() => new("world", "world_left", "world_right", "world_up", "world_down", new ButtonSpec[]
    {
        new("world_attack", "Attack"), new("world_jump", "Jump"), new("world_dodge", "Dodge"), new("world_defend", "Guard"),
        new("world_interact", "Interact"), new("world_run", "Run"), new("world_bike", "Vehicle"),
        new("world_map", "Map", TouchZone.TopRow), new("world_swap", "Squad", TouchZone.TopRow),
    });

    /// <summary>The 3D missions. Run is held; Squad is hidden until a second operative joins.</summary>
    public static TouchLayout Street3D(string ability = "Parry") => new("street3d", "world_left", "world_right", "world_up", "world_down", new ButtonSpec[]
    {
        new("world_attack", "Attack"), new("world_jump", "Jump"), new("street_dodge", "Dodge"), new("world_defend", ability),
        new("street_special", "Special"),
        new("world_run", "Run"),
        // Shown only while Kaito is the active operative.
        new("street_skill3", "Wave"), new("street_ultimate", "Ultimate"),
        new("escape", "Pause", TouchZone.TopRow), new("world_swap", "Squad", TouchZone.TopRow),
    });

    /// <summary>"isometric" or "world"; anything else is the platformer layout.</summary>
    public static TouchLayout ByName(string layoutName) => layoutName switch
    {
        "isometric" => Isometric(),
        "world" => World(),
        _ => Platformer(),
    };

    /// <summary>Every action this layout can press.</summary>
    public List<string> Actions()
    {
        var result = new List<string>();
        foreach (string action in new[] { Left, Right, Up, Down })
        {
            if (action.Length > 0)
                result.Add(action);
        }
        foreach (ButtonSpec button in Buttons)
            result.Add(button.Action);
        return result;
    }

    /// <summary>Splits a stick vector (+Y down) into action strengths; inside the dead zone all release.</summary>
    public Dictionary<string, float> StickStrengths(Vector2 stick, float deadZone = 0.15f)
    {
        var result = new Dictionary<string, float>();
        bool idle = stick.Length() < deadZone;
        foreach (var (action, value) in new[] { (Left, -stick.X), (Right, stick.X), (Up, -stick.Y), (Down, stick.Y) })
        {
            if (action.Length > 0)
                result[action] = idle ? 0f : Mathf.Clamp(value, 0f, 1f);
        }
        return result;
    }
}
