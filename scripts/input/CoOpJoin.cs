using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Wardline;

/// <summary>
/// Lets player 2 join or leave by holding Start for a second, and says so on screen. A controller can only join
/// once player 1 has used something else (the keyboard, the mouse or another controller), so one person with one
/// controller can never lose it by accident.
/// </summary>
public partial class CoOpJoin : CanvasLayer
{
    /// <summary>How long Start must be held, in seconds.</summary>
    public const double HoldSeconds = 1.0;

    /// <summary>Keyboard and mouse count as device -1; controllers as their own number.</summary>
    private static readonly HashSet<int> Used = new();

    private readonly Dictionary<int, double> _held = new();
    private readonly HashSet<int> _pads = new();
    private Label _message;
    private double _showing;

    /// <summary>Called after player 2 joins or leaves.</summary>
    public System.Action Changed;

    /// <summary>Keeps running while the game is paused: holding Start also opens the pause menu.</summary>
    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        Layer = 95;
        _message = new Label { HorizontalAlignment = HorizontalAlignment.Center, Visible = false };
        _message.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide);
        _message.OffsetTop = 110;
        _message.AddThemeFontSizeOverride("font_size", 26);
        _message.AddThemeColorOverride("font_outline_color", Colors.Black);
        _message.AddThemeConstantOverride("outline_size", 6);
        AddChild(_message);
    }

    /// <summary>Notes which devices are in use; never consumes an event.</summary>
    public override void _Input(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventKey { Pressed: true }:
            case InputEventMouseButton { Pressed: true } mouse when mouse.Device != (int)InputEvent.DeviceIdEmulation:
                Used.Add(-1);
                break;
            case InputEventJoypadButton button:
                _pads.Add(button.Device);
                if (button.Pressed && button.ButtonIndex != JoyButton.Start)
                    Used.Add(button.Device);
                break;
            case InputEventJoypadMotion motion when Mathf.Abs(motion.AxisValue) > 0.5f:
                _pads.Add(motion.Device);
                Used.Add(motion.Device);
                break;
        }
    }

    /// <summary>Times the held Start buttons.</summary>
    public override void _Process(double delta)
    {
        if (_showing > 0 && (_showing -= delta) <= 0)
            _message.Visible = false;
        _pads.UnionWith(Input.GetConnectedJoypads());
        foreach (int pad in _pads)
        {
            if (!Input.IsJoyButtonPressed(pad, JoyButton.Start))
            {
                _held.Remove(pad);
                continue;
            }
            double before = _held.GetValueOrDefault(pad);
            _held[pad] = before + delta;
            if (before < HoldSeconds && _held[pad] >= HoldSeconds)
                Toggle(pad);
        }
    }

    /// <summary>Joins or removes the player on this controller.</summary>
    public void Toggle(int pad)
    {
        if (CoOp.Device == pad)
        {
            CoOp.Leave();
            Show("Player 2 left");
        }
        else if (!CoOp.Active && !NintendoControllerBlock.IsRejected(pad) && Used.Any(device => device != pad))
        {
            CoOp.Join(pad);
            Show("Player 2 joined");
        }
        else
            return;
        Changed?.Invoke();
    }

    /// <summary>Forgets which devices have been used, for tests.</summary>
    public static void ForgetDevices() => Used.Clear();

    /// <summary>Shows a short message.</summary>
    private void Show(string text)
    {
        _message.Text = text;
        _message.Visible = true;
        _showing = 3;
    }
}
