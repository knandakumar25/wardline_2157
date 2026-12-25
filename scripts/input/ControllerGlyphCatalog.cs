using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using Godot;
using static Wardline.PromptTypes;

namespace Wardline;

/// <summary>
/// Lookup from a physical controller input to its button image, and from a controller identity to an
/// image set. The images are Kenney "Input Prompts" 1.5A (CC0) under res://assets/ui/input_prompts/;
/// see that folder's README. Nothing here touches the scene tree.
/// </summary>
public static class ControllerGlyphCatalog
{
    /// <summary>Root folder holding one subfolder per image set.</summary>
    public const string Root = "res://assets/ui/input_prompts/";

    /// <summary>USB vendor IDs used to pick a set before falling back to the reported name.</summary>
    public const int Microsoft = 0x045E, Sony = 0x054C, Nintendo = 0x057E;

    /// <summary>Folder name for a set, or "" for none.</summary>
    public static string Folder(GlyphSet set) => set switch
    {
        GlyphSet.Xbox360 => "xbox_360",
        GlyphSet.XboxOne => "xbox_one",
        GlyphSet.XboxSeries => "xbox_series",
        GlyphSet.Ps5 => "ps5",
        GlyphSet.Switch2 => "switch2",
        _ => "",
    };

    /// <summary>The text-label family that matches a set.</summary>
    public static ControllerFamily FamilyOf(GlyphSet set) => set switch
    {
        GlyphSet.Xbox360 or GlyphSet.XboxOne or GlyphSet.XboxSeries => ControllerFamily.Xbox,
        GlyphSet.Ps5 => ControllerFamily.PlayStation,
        GlyphSet.Switch2 => ControllerFamily.Nintendo,
        _ => ControllerFamily.Unknown,
    };

    /// <summary>
    /// Image path for one controller binding, or "" when the set has none. <paramref name="code"/> is
    /// the JoyButton or JoyAxis number; <paramref name="direction"/> is the sign of an axis binding.
    /// </summary>
    public static string Path(GlyphSet set, InputKind kind, int code, float direction)
    {
        string folder = Folder(set);
        if (folder.Length == 0)
            return "";
        string name = kind switch
        {
            InputKind.ControllerButton => ButtonName((JoyButton)code, set),
            InputKind.ControllerAxis => AxisName((JoyAxis)code, direction),
            _ => "",
        };
        return name.Length == 0 ? "" : Root + folder + "/" + name + ".png";
    }

    /// <summary>Every button file name a set provides (PS5 has no Guide image).</summary>
    public static List<string> FileNames(GlyphSet set)
    {
        var names = new List<string>
        {
            "face_south", "face_east", "face_west", "face_north", "back", "start", "shoulder_left",
            "shoulder_right", "trigger_left", "trigger_right", "stick_left_press", "stick_right_press",
        };
        if (set != GlyphSet.Ps5)
            names.Add("guide");
        foreach (string d in new[] { "up", "down", "left", "right" })
        {
            names.Add("dpad_" + d);
            names.Add("stick_left_" + d);
            names.Add("stick_right_" + d);
        }
        return names;
    }

    /// <summary>Maps a button to its file name; PS5 has no Home image, so Guide stays text there.</summary>
    private static string ButtonName(JoyButton button, GlyphSet set) => button switch
    {
        JoyButton.A => "face_south",
        JoyButton.B => "face_east",
        JoyButton.X => "face_west",
        JoyButton.Y => "face_north",
        JoyButton.Back => "back",
        JoyButton.Start => "start",
        JoyButton.Guide => set == GlyphSet.Ps5 ? "" : "guide",
        JoyButton.LeftShoulder => "shoulder_left",
        JoyButton.RightShoulder => "shoulder_right",
        JoyButton.LeftStick => "stick_left_press",
        JoyButton.RightStick => "stick_right_press",
        JoyButton.DpadUp => "dpad_up",
        JoyButton.DpadDown => "dpad_down",
        JoyButton.DpadLeft => "dpad_left",
        JoyButton.DpadRight => "dpad_right",
        _ => "",
    };

    /// <summary>Maps a signed stick direction or a trigger to its file name. Y is negative upward.</summary>
    private static string AxisName(JoyAxis axis, float direction) => axis switch
    {
        JoyAxis.LeftX => direction < 0 ? "stick_left_left" : "stick_left_right",
        JoyAxis.LeftY => direction < 0 ? "stick_left_up" : "stick_left_down",
        JoyAxis.RightX => direction < 0 ? "stick_right_left" : "stick_right_right",
        JoyAxis.RightY => direction < 0 ? "stick_right_up" : "stick_right_down",
        JoyAxis.TriggerLeft => "trigger_left",
        JoyAxis.TriggerRight => "trigger_right",
        _ => "",
    };

    /// <summary>
    /// The closest image set for a connected controller (owner decision, 2026-11-17). USB IDs win when
    /// reported; the name is the fallback. Vendor and product are 0 when unknown.
    /// </summary>
    public static GlyphSet Detect(string name, int vendor, int product)
    {
        switch (vendor)
        {
            case Microsoft:
                return product switch
                {
                    // Wired, wireless-receiver and Play and Charge Xbox 360 pads.
                    0x028E or 0x028F or 0x0291 or 0x02A1 or 0x0719 => GlyphSet.Xbox360,
                    // Xbox One, One S and Elite pads (USB and Bluetooth).
                    0x02D1 or 0x02DD or 0x02E0 or 0x02E3 or 0x02EA or 0x02FD or 0x0B00 or 0x0B05 or 0x0B20 or 0x0B22 => GlyphSet.XboxOne,
                    0x0B12 or 0x0B13 => GlyphSet.XboxSeries,
                    _ => FromName(name, GlyphSet.XboxSeries),
                };
            case Sony:
                return GlyphSet.Ps5;
            case Nintendo:
                return GlyphSet.Switch2;
            default:
                return FromName(name, GlyphSet.None);
        }
    }

    /// <summary>
    /// Reads a USB ID that Godot reported as a number or as decimal text; "0x" hexadecimal is accepted.
    /// Returns 0 when unreadable.
    /// </summary>
    public static int ParseId(string text)
    {
        string value = text.Trim();
        if (value.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            return int.TryParse(value.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int hex) ? hex : 0;
        // A float-typed value prints as "1118" or "1118.0"; drop the fraction.
        int dot = value.IndexOf('.');
        if (dot >= 0)
            value = value.Substring(0, dot);
        return int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int number) && number > 0 ? number : 0;
    }

    /// <summary>Name-only detection; <paramref name="fallback"/> is used when no family word matches.</summary>
    private static GlyphSet FromName(string name, GlyphSet fallback)
    {
        string lower = name.ToLowerInvariant();
        bool Has(string word) => lower.Contains(word, StringComparison.Ordinal);
        // Generation words only count next to an Xbox word, so "Series" elsewhere is not an Xbox pad.
        bool xbox = Has("xbox") || Has("x-box") || Has("microsoft");
        if (xbox && Has("360"))
            return GlyphSet.Xbox360;
        if (xbox && Regex.IsMatch(lower, @"\bone\b"))
            return GlyphSet.XboxOne;
        if (xbox && Has("series"))
            return GlyphSet.XboxSeries;
        return InputPromptLabels.DetectFamily(lower) switch
        {
            ControllerFamily.Xbox => GlyphSet.XboxSeries,
            ControllerFamily.PlayStation => GlyphSet.Ps5,
            ControllerFamily.Nintendo => GlyphSet.Switch2,
            _ => fallback,
        };
    }

    /// <summary>The set a saved style forces. Automatic and Keyboard force none.</summary>
    public static GlyphSet ForcedSet(GlyphStyle style) => style switch
    {
        GlyphStyle.Xbox => GlyphSet.XboxSeries,
        GlyphStyle.PlayStation => GlyphSet.Ps5,
        GlyphStyle.NintendoSwitch => GlyphSet.Switch2,
        GlyphStyle.Xbox360 => GlyphSet.Xbox360,
        GlyphStyle.XboxOne => GlyphSet.XboxOne,
        _ => GlyphSet.None,
    };

    /// <summary>The set a console build always uses, from its export feature tags; none on desktop.</summary>
    public static GlyphSet PlatformSet(Func<string, bool> hasFeature) =>
        hasFeature("xbox") ? GlyphSet.XboxSeries
        : hasFeature("ps5") ? GlyphSet.Ps5
        : hasFeature("switch2") ? GlyphSet.Switch2
        : GlyphSet.None;
}
