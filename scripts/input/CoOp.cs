using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Wardline;

/// <summary>
/// Local co-op for two. Player 2 has one controller to themself: every shared action stops listening to it, so
/// it drives only the second character, which reads it through <see cref="Held"/> and <see cref="Stick"/>.
/// </summary>
public static class CoOp
{
    /// <summary>Player 2's controller, or -1 when one person is playing.</summary>
    public static int Device { get; private set; } = -1;

    /// <summary>True while a second player is in.</summary>
    public static bool Active => Device >= 0;

    private static bool _watching;

    /// <summary>Gives a controller to player 2.</summary>
    public static void Join(int device)
    {
        if (!_watching)
        {
            _watching = true;
            Input.Singleton.JoyConnectionChanged += OnConnectionChanged;
        }
        Device = device;
        NintendoControllerBlock.Reserve(device);
        // Whatever the pad was holding would otherwise stay held for player 1.
        foreach (StringName action in InputMap.GetActions())
            Input.ActionRelease(action);
    }

    /// <summary>Takes player 2 out and hands the controller back to the shared actions.</summary>
    public static void Leave()
    {
        Device = -1;
        NintendoControllerBlock.Reserve(-1);
    }

    /// <summary>A pad that goes away (unplugged, out of range or out of battery) takes its player with it.</summary>
    private static void OnConnectionChanged(long device, bool connected)
    {
        if (!connected && device == Device)
            Leave();
    }

    /// <summary>How far player 2 holds an action, 0 to 1, by the controller bindings the action has now.</summary>
    public static float Strength(StringName action)
    {
        if (!Active || !InputMap.HasAction(action))
            return 0;
        float best = 0;
        foreach (InputEvent input in InputMap.ActionGetEvents(action))
            if (input is InputEventJoypadButton button && Input.IsJoyButtonPressed(Device, button.ButtonIndex))
                best = 1;
            else if (input is InputEventJoypadMotion motion)
            {
                float value = Input.GetJoyAxis(Device, motion.Axis) * Mathf.Sign(motion.AxisValue);
                if (value > InputMap.ActionGetDeadzone(action))
                    best = Mathf.Max(best, value);
            }
        return best;
    }

    /// <summary>True while player 2 holds an action.</summary>
    public static bool Held(StringName action) => Strength(action) > 0;

    /// <summary>Player 2's movement, no longer than 1.</summary>
    public static Vector2 Stick() => new Vector2(Strength("world_right") - Strength("world_left"),
        Strength("world_down") - Strength("world_up")).LimitLength(1);

    /// <summary>
    /// The operative player 2 starts as, or changes to: the next one who has joined after <paramref name="current"/>,
    /// skipping player 1's. When player 1's is the only one, both play it.
    /// </summary>
    public static string NextOperative(string current, string playerOne)
    {
        List<string> open = OperativeRoster.Current.Available().Where(name => name != playerOne).ToList();
        return open.Count == 0 ? playerOne : open[(open.IndexOf(current) + 1) % open.Count];
    }
}
