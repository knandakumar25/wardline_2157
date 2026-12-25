using System;
using System.Linq;
using Godot;
using static Wardline.PromptTypes;

namespace Wardline;

/// <summary>Static text helpers for input prompts: family detection, button and axis labels, localization.</summary>
public static class InputPromptLabels
{
    /// <summary>Maps recognized reported identities; unknown pads keep neutral position labels.</summary>
    public static ControllerFamily DetectFamily(string identity)
    {
        string name = identity.ToLowerInvariant();
        bool Has(params string[] words) => words.Any(word => name.Contains(word, StringComparison.Ordinal));
        if (Has("playstation", "dualshock", "dualsense", "sony", "ps4", "ps5"))
            return ControllerFamily.PlayStation;
        if (Has("nintendo", "switch", "joy-con"))
            return ControllerFamily.Nintendo;
        return Has("xbox", "xinput", "microsoft") ? ControllerFamily.Xbox : ControllerFamily.Unknown;
    }

    /// <summary>Names physical positions without changing the button's gameplay assignment.</summary>
    public static string ButtonLabel(int code, ControllerFamily family)
    {
        if (code >= 0 && code < 4)
        {
            string[] faces = family switch
            {
                ControllerFamily.Xbox => new[] { "A", "B", "X", "Y" },
                ControllerFamily.PlayStation => new[] { "Cross", "Circle", "Square", "Triangle" },
                ControllerFamily.Nintendo => new[] { "B", "A", "Y", "X" },
                _ => new[] { "South face", "East face", "West face", "North face" },
            };
            return faces[code];
        }
        bool ps = family == ControllerFamily.PlayStation;
        bool nintendo = family == ControllerFamily.Nintendo;
        bool xbox = family == ControllerFamily.Xbox;
        return (JoyButton)code switch
        {
            JoyButton.Back => ps ? "Create / Share" : nintendo ? "Minus" : "Back / View",
            JoyButton.Start => ps ? "Options" : nintendo ? "Plus" : "Start / Menu",
            JoyButton.Guide => "Guide",
            JoyButton.LeftStick => "Left stick press",
            JoyButton.RightStick => "Right stick press",
            JoyButton.LeftShoulder => ps ? "L1" : nintendo ? "L" : xbox ? "LB" : "Left shoulder",
            JoyButton.RightShoulder => ps ? "R1" : nintendo ? "R" : xbox ? "RB" : "Right shoulder",
            JoyButton.DpadUp => "D-pad up",
            JoyButton.DpadDown => "D-pad down",
            JoyButton.DpadLeft => "D-pad left",
            JoyButton.DpadRight => "D-pad right",
            _ => $"Button {code}",
        };
    }

    /// <summary>Names signed stick directions and controller-family trigger positions.</summary>
    public static string AxisLabel(JoyAxis axis, float direction, ControllerFamily family)
    {
        bool ps = family == ControllerFamily.PlayStation;
        bool nintendo = family == ControllerFamily.Nintendo;
        bool xbox = family == ControllerFamily.Xbox;
        switch (axis)
        {
            case JoyAxis.LeftX: return direction < 0 ? "Left stick left" : "Left stick right";
            case JoyAxis.LeftY: return direction < 0 ? "Left stick up" : "Left stick down";
            case JoyAxis.RightX: return direction < 0 ? "Right stick left" : "Right stick right";
            case JoyAxis.RightY: return direction < 0 ? "Right stick up" : "Right stick down";
            case JoyAxis.TriggerLeft: return ps ? "L2" : nintendo ? "ZL" : xbox ? "LT" : "Left trigger";
            case JoyAxis.TriggerRight: return ps ? "R2" : nintendo ? "ZR" : xbox ? "RT" : "Right trigger";
            default:
                int sign = Math.Sign((int)direction);
                return $"Axis {(int)axis} {(direction > 0 ? "+" : "")}{sign}";
        }
    }

    /// <summary>Localizes labels and short direction combinations with English fallback.</summary>
    public static string TranslateLabel(string source)
    {
        static string Tr(string text) => TranslationServer.Translate(text).ToString();
        string translated = Tr(source);
        if (translated != source)
            return translated;
        // Stick and wheel labels are short combinations of independently localized terms.
        foreach (string stem in new[] { "Left stick", "Right stick", "Wheel", "D-pad" })
        {
            if (source.StartsWith(stem + " ", StringComparison.Ordinal))
            {
                string suffix = source.Substring(stem.Length + 1);
                suffix = suffix.Substring(0, 1).ToUpperInvariant() + suffix.Substring(1);
                return Tr(stem) + " " + Tr(suffix);
            }
        }
        return source;
    }

    /// <summary>User-facing action titles for the compatibility banner.</summary>
    public static string ActionLabel(string action) => TranslateLabel(action switch
    {
        "ui_up" or "iso_move_up" or "world_up" => "Up",
        "ui_down" or "iso_move_down" or "world_down" => "Down",
        "ui_left" or "iso_move_left" or "world_left" or "left" => "Left",
        "ui_right" or "iso_move_right" or "world_right" or "right" => "Right",
        "ui_accept" or "home_start" => "Select",
        "ui_cancel" => "Back",
        "escape" or "iso_pause" => "Pause",
        "jump" => "Jump",
        "story_advance" => "Advance",
        "story_skip" or "cinematic_skip" or "cinematic_skip_back" or "deployment_skip" => "Skip",
        "iso_primary_attack" or "world_attack" or "attack" => "Attack",
        "iso_special_ability" or "karate" => "Ability",
        "iso_dash" or "dash" => "Dash",
        "iso_interact" or "world_interact" => "Interact",
        "world_map" => "Map",
        "squad_next" or "world_swap" => "Switch Operative",
        "squad_previous" => "Previous operative",
        "world_zoom_in" => "Zoom in",
        "world_zoom_out" => "Zoom out",
        "world_run" => "Run",
        "world_bike" => "Bike",
        "world_dodge" => "Dodge",
        "world_defend" => "Guard",
        _ => action,
    });
}
